import {schnorr} from '@noble/curves/secp256k1.js';
import {ed25519} from '@noble/curves/ed25519.js';
import {blake2b} from '@noble/hashes/blake2.js';
import {bytesToHex,hexToBytes} from '@noble/hashes/utils.js';
import {canonicalJson,isDigest,utf8} from './integrity.js';
import {accountScript} from '../src/wallet-verifier.js';

export const ORBIT_VERSION=1;
export const ORBIT_PROTOCOL='cellcloud-orbit';
export const ORBIT_AUTH_PROTOCOL='cellcloud-orbit-auth';
export const ORBIT_LICENSE_PROTOCOL='cellcloud-orbit-license';
export const ORBIT_PLAN=Object.freeze({id:'orbit-6m',months:6,testnetPrice:'250',mainnetPrice:'250',split:'100/0'});
export const ORBIT_PRICE_SOMPI='25000000000';
export const orbitPaymentPayload=projectId=>'cellcloud-orbit-licence:'+projectId;
export const ORBIT_LICENSE_PUBLIC_KEY='fc8f49ac879e7b811453708c54df403587439a1ab45ed1275c0e3e2b8fb78e14';
export const ORBIT_AUTH_TTL_MS=5*60*1000;
export const ORBIT_SESSION_TTL_MS=60*60*1000;
export const ORBIT_LIMITS=Object.freeze({
 projects:8,
 users:10000,
 recordsPerUser:10000,
 recordBytes:64*1024,
 projectBytes:256*1024*1024,
 page:200
});

export function orbitAuthMessage(body){
 return 'CellCloud Orbit wallet login (not a payment)\n'+canonicalJson(body);
}
export function orbitKeyMessage(projectId,address){
 if(!isOrbitProjectId(projectId))throw Error('ORBIT_INVALID_PROJECT');
 if(typeof address!=='string'||address.length>100)throw Error('ORBIT_WALLET_MISMATCH');
 return 'CellCloud Orbit encryption key v1\nProject: '+projectId+'\nWallet: '+address+'\nThis signature derives a local encryption key. It does not authorise a payment or a transaction.';
}
export function orbitLicenseMessage(body){
 return 'CellCloud Orbit license v1\n'+canonicalJson(body);
}
export function verifyOrbitWalletSignature(message,signature,publicKey){
 let valid=false;
 try{
  valid=typeof signature==='string'&&/^[a-f0-9]{128}$/.test(signature)&&isDigest(publicKey)&&
   schnorr.verify(hexToBytes(signature),blake2b(utf8(message),{dkLen:32,key:utf8('PersonalMessageSigningHash')}),hexToBytes(publicKey));
 }catch{}
 if(!valid)throw Error('ORBIT_SIGNATURE_INVALID');
 return true;
}
export function signOrbitLicense(body,privateKey){
 const value={...body};return {body:value,signature:bytesToHex(ed25519.sign(utf8(orbitLicenseMessage(value)),hexToBytes(privateKey)))};
}
export function verifyOrbitLicense(license,{projectId,owner,now=Date.now(),publicKey=ORBIT_LICENSE_PUBLIC_KEY}={}){
 const b=license?.body,fields='expiresAt,issuedAt,owner,plan,price,projectId,protocol,version';
 if(!b||Object.keys(b).sort().join(',')!==fields||b.protocol!==ORBIT_LICENSE_PROTOCOL||b.version!==1||
    !isOrbitProjectId(b.projectId)||typeof b.owner!=='string'||b.plan!==ORBIT_PLAN.id||
    !Number.isSafeInteger(b.issuedAt)||!Number.isSafeInteger(b.expiresAt)||
    b.price?.testnet!==ORBIT_PLAN.testnetPrice||b.price?.mainnet!==ORBIT_PLAN.mainnetPrice)throw Error('ORBIT_LICENSE_INVALID');
 if(b.projectId!==projectId||b.owner!==owner)throw Error('ORBIT_LICENSE_INVALID');
 if(b.issuedAt>now+60000||b.expiresAt<=now)throw Error('ORBIT_LICENSE_EXPIRED');
 let valid=false;
 try{valid=typeof license.signature==='string'&&ed25519.verify(hexToBytes(license.signature),utf8(orbitLicenseMessage(b)),hexToBytes(publicKey));}catch{}
 if(!valid)throw Error('ORBIT_LICENSE_INVALID');
 return b;
}
export function pilotOrbitLicense(projectId,owner,now=Date.now()){
 return {status:'pilot',plan:ORBIT_PLAN.id,issuedAt:now,expiresAt:now+ORBIT_PLAN.months*30*24*60*60*1000,price:{testnet:ORBIT_PLAN.testnetPrice,mainnet:ORBIT_PLAN.mainnetPrice}};
}
export function orbitLicenseActive(license,{now=Date.now()}={}){
 return Boolean(license&&['pilot','active'].includes(license.status)&&Number.isSafeInteger(license.expiresAt)&&license.expiresAt>now);
}

export function isOrbitProjectId(value){return typeof value==='string'&&/^[a-f0-9]{32}$/.test(value);}
export function isOrbitAppKey(value){return isDigest(value);}
export function isOrbitCollection(value){return typeof value==='string'&&/^[a-z0-9][a-z0-9_-]{0,31}$/.test(value)&&!['__proto__','constructor','prototype'].includes(value);}
export function isOrbitRecordId(value){return typeof value==='string'&&/^[A-Za-z0-9_-]{1,64}$/.test(value);}
export function normalizeOrbitOrigin(value){
 if(typeof value!=='string'||!value)throw Error('ORBIT_INVALID_ORIGIN');
 let url;try{url=new URL(value);}catch{throw Error('ORBIT_INVALID_ORIGIN');}
 if(url.origin!==value||url.username||url.password||url.pathname!=='/'||url.search||url.hash||!['https:','http:'].includes(url.protocol)||
    url.protocol==='http:'&&!['127.0.0.1','localhost','[::1]'].includes(url.hostname))throw Error('ORBIT_INVALID_ORIGIN');
 return value;
}
export function validateOrbitOwner(address,publicKey){
 if(typeof address!=='string'||!isDigest(publicKey))throw Error('ORBIT_WALLET_MISMATCH');
 let script;try{script=accountScript(address,{testnetOnly:true});}catch{throw Error('ORBIT_WALLET_MISMATCH');}
 if(script!=='000020'+publicKey+'ac')throw Error('ORBIT_WALLET_MISMATCH');
 return true;
}
export function validateOrbitCiphertext(value){
 if(typeof value!=='string'||value.length>Math.ceil(ORBIT_LIMITS.recordBytes*4/3)+4||value.length%4!==0||!/^[A-Za-z0-9+/]+={0,2}$/.test(value))throw Error('ORBIT_RECORD_INVALID');
 const bytes=Buffer.from(value,'base64');
 if(bytes.length<16||bytes.length>ORBIT_LIMITS.recordBytes||bytes.toString('base64')!==value)throw Error('ORBIT_RECORD_INVALID');
 return bytes.length;
}
export function validateOrbitIv(value){
 if(typeof value!=='string'||value.length!==16||!/^[A-Za-z0-9+/]+={0,2}$/.test(value))throw Error('ORBIT_RECORD_INVALID');
 const bytes=Buffer.from(value,'base64');
 if(bytes.length!==12||bytes.toString('base64')!==value)throw Error('ORBIT_RECORD_INVALID');
 return true;
}
