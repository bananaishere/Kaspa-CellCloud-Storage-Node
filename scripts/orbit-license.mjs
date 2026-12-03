#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import {ed25519} from '@noble/curves/ed25519.js';
import {bytesToHex,hexToBytes,randomBytes} from '@noble/hashes/utils.js';
import {ORBIT_PLAN,ORBIT_LICENSE_PROTOCOL,signOrbitLicense,verifyOrbitLicense} from '../protocol/orbit.js';
import {accountScript} from '../src/wallet-verifier.js';

const [command,...args]=process.argv.slice(2);
const option=name=>{const index=args.indexOf('--'+name);return index>=0?args[index+1]:undefined;};
const fail=message=>{console.error(message);process.exit(1);};
if(command==='generate'){
 const out=option('out');if(!out)fail('Usage: orbit-license generate --out FILE');
 const key=bytesToHex(randomBytes(32));const directory=path.dirname(out);if(directory!=='.')fs.mkdirSync(directory,{recursive:true});fs.writeFileSync(out,key+'\n',{mode:0o600});
 console.log(JSON.stringify({privateKey:out,publicKey:bytesToHex(ed25519.getPublicKey(hexToBytes(key)))},null,2));process.exit(0);
}
if(command==='issue'){
 const keyFile=option('key'),projectId=option('project'),owner=option('owner'),months=Number(option('months')||ORBIT_PLAN.months);
 if(!keyFile||!projectId||!owner)fail('Usage: orbit-license issue --key FILE --project ID --owner ADDRESS [--months 6]');
 if(!/^[a-f0-9]{32}$/.test(projectId))fail('Invalid project id');
 try{accountScript(owner,{testnetOnly:true});}catch{fail('Invalid Testnet-10 owner address');}
 if(!Number.isSafeInteger(months)||months<1||months>24)fail('Invalid months');
 let privateKey;try{privateKey=fs.readFileSync(keyFile,'utf8').trim();}catch{fail('Cannot read license key');}
 if(!/^[a-f0-9]{64}$/.test(privateKey))fail('Invalid license key');
 const now=Date.now(),body={version:1,protocol:ORBIT_LICENSE_PROTOCOL,projectId,owner,plan:ORBIT_PLAN.id,issuedAt:now,expiresAt:now+months*30*24*60*60*1000,price:{testnet:ORBIT_PLAN.testnetPrice,mainnet:ORBIT_PLAN.mainnetPrice}};
 const license=signOrbitLicense(body,privateKey);
 console.log(JSON.stringify(license,null,2));process.exit(0);
}
if(command==='verify'){
 const raw=option('license');if(!raw)fail('Usage: orbit-license verify --license FILE_OR_JSON');
 let value;try{const source=fs.existsSync(raw)?fs.readFileSync(raw,'utf8').replace(/^\uFEFF/,''):raw;value=JSON.parse(source);}catch{fail('Invalid licence JSON');}
 const projectId=option('project')||value?.body?.projectId,owner=option('owner')||value?.body?.owner;
 try{const body=verifyOrbitLicense(value,{projectId,owner,now:Date.now()});console.log(JSON.stringify({valid:true,projectId:body.projectId,owner:body.owner,expiresAt:body.expiresAt},null,2));}
 catch(error){fail(error.message);}
 process.exit(0);
}
fail('Commands: generate | issue | verify');
