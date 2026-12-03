import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import WebSocket from 'ws';
import {sdk as k} from '../lab/kaspa/payment.mjs';
import {PeerStore} from '../peer/store.mjs';
import {startPeerServer} from '../peer/server.mjs';
import {PeerClient} from '../src/peer-client.js';
import {ed25519} from '@noble/curves/ed25519.js';
import {bytesToHex,hexToBytes,randomBytes} from '@noble/hashes/utils.js';
import {ORBIT_PLAN,signOrbitLicense,verifyOrbitLicense,pilotOrbitLicense,orbitLicenseActive} from '../protocol/orbit.js';
import {paymentEngine} from '../protocol/payment-engine.js';
import {NETWORKS} from '../protocol/network.js';

const ownerKey=new k.PrivateKey('01'.repeat(32)),owner=ownerKey.toPublicKey().toAddress('testnet').toString();
const userKey=new k.PrivateKey('02'.repeat(32)),userPublic=userKey.toPublicKey().toString().slice(-64),user=userKey.toPublicKey().toAddress('testnet').toString();

async function temp(t){const directory=await fs.mkdtemp(path.join(os.tmpdir(),'cellcloud-orbit-'));t.after(()=>fs.rm(directory,{recursive:true,force:true}));return directory;}
function clientFor(port,origin='http://127.0.0.1:5191'){return new PeerClient({url:'ws://127.0.0.1:'+port+'/peer',socketFactory:url=>new WebSocket(url,{headers:{Origin:origin}}),timeoutMs:4000});}
async function ownerPeer(server,store){
 const peer=clientFor(server.port),hello=await peer.connect();peer.trust(hello.nodeId);
 const token=JSON.parse(await fs.readFile(store.grantPath,'utf8')).token;await peer.request('auth',{token});return peer;
}

test('Orbit license signatures bind project, owner, plan and six-month price',()=>{
 const now=Date.now(),privateKey=bytesToHex(randomBytes(32)),publicKey=bytesToHex(ed25519.getPublicKey(hexToBytes(privateKey)));
 const projectId='ab'.repeat(16),body={version:1,protocol:'cellcloud-orbit-license',projectId,owner,plan:ORBIT_PLAN.id,issuedAt:now,expiresAt:now+ORBIT_PLAN.months*30*24*60*60*1000,price:{testnet:'250',mainnet:'250'}};
 const license=signOrbitLicense(body,privateKey);
 assert.equal(verifyOrbitLicense(license,{projectId,owner,now,publicKey}).plan,ORBIT_PLAN.id);
 assert.throws(()=>verifyOrbitLicense(license,{projectId:'cd'.repeat(16),owner,now,publicKey}),/ORBIT_LICENSE/);
 assert.throws(()=>verifyOrbitLicense(license,{projectId,owner:user,now,publicKey}),/ORBIT_LICENSE/);
 assert.throws(()=>verifyOrbitLicense({...license,signature:'00'.repeat(64)},
  {projectId,owner,now,publicKey}),/ORBIT_LICENSE/);
 assert.equal(orbitLicenseActive(pilotOrbitLicense(projectId,owner,now),{now}),true);
 assert.equal(orbitLicenseActive(pilotOrbitLicense(projectId,owner,now),{now:now+ORBIT_PLAN.months*30*24*60*60*1000+1}),false);
});

test('Orbit stores only ciphertext, authenticates a wallet, paginates records and exposes aggregate metadata to the owner',async t=>{
 const directory=await temp(t),store=await new PeerStore({directory,quotaBytes:64*1024**2}).init();
 store.rpc={verifyOrbit:async()=>({accepted:true,confirmations:1})};
 let server=await startPeerServer({store,origins:['http://127.0.0.1:5191','http://127.0.0.1:5192']});
 const peer=await ownerPeer(server,store);t.after(async()=>{peer.close();await server.close();});
 const created=await peer.request('orbitProjectCreate',{name:'Notes',owner,appOrigin:'http://127.0.0.1:5191'});
 assert.match(created.project.id,/^[a-f0-9]{32}$/);assert.match(created.project.appKey,/^[a-f0-9]{64}$/);
 const {id:projectId,appKey}=created.project;
 const challenge=await peer.request('orbitChallenge',{projectId,appKey,address:user,publicKey:userPublic});
 assert.equal(challenge.body.origin,'http://127.0.0.1:5191');
 const signature=k.signMessage({message:challenge.message,privateKey:userKey});
 const session=await peer.request('orbitAuth',{nonce:challenge.body.nonce,signature});
 assert.match(session.token,/^[a-f0-9]{64}$/);
 const ciphertext=Buffer.alloc(48,7).toString('base64'),iv=Buffer.alloc(12,3).toString('base64');
 await peer.request('orbitPut',{token:session.token,collection:'profile',id:'me',ciphertext,iv});
 const fetched=await peer.request('orbitGet',{token:session.token,collection:'profile',id:'me'});
 assert.equal(fetched.record.ciphertext,ciphertext);assert.equal(fetched.record.iv,iv);
 const listed=await peer.request('orbitList',{token:session.token,collection:'profile',limit:10});
 assert.equal(listed.records.length,1);assert.equal(listed.records[0].id,'me');
 const stats=await peer.request('orbitProjectStats',{projectId});
 assert.equal(stats.project.stats.users,1);assert.equal(stats.project.stats.records,1);assert.equal(stats.project.stats.bytes,48);
 assert.equal(stats.project.collections.profile.records,1);
 assert.equal(JSON.stringify(stats).includes(user),false,'owner metadata must not list the end-user wallet');
 assert.equal(stats.project.license.plan,'orbit-6m');assert.equal(stats.project.license.price.testnet,'250');
 const engine=paymentEngine(k),utxo={outpoint:{transactionId:'22'.repeat(32),index:0},amount:'30000000000',scriptPublicKey:k.payToAddressScript(new k.Address(owner)).toJSON(),blockDaaScore:'10',isCoinbase:false};
 const plan=engine.prepareOrbitPayment({networkId:'testnet-10',address:owner,treasuryAddress:NETWORKS['testnet-10'].treasury,projectId,utxos:[utxo],virtualDaaScore:100,feeRate:1});
 Object.assign(plan,{anchor:'aa'.repeat(32),chainVerified:true,expiresAt:Date.now()+120000});
 const unsigned=k.Transaction.deserializeFromSafeJSON(plan.unsignedJson),signed=k.signTransaction(unsigned,[ownerKey],true),signedJson=signed.serializeToSafeJSON();unsigned.free();signed.free();
 const activated=await peer.request('orbitActivatePayment',{projectId,plan,signedJson});
 assert.equal(activated.project.license.status,'active');assert.equal(activated.project.license.payment.transactionId,plan.transactionId);
 assert.ok(activated.project.license.expiresAt>stats.project.license.expiresAt);
 await assert.rejects(()=>peer.request('orbitActivatePayment',{projectId,plan,signedJson}),/ORBIT_LICENSE_INVALID/);
 await assert.rejects(()=>peer.request('orbitChallenge',{projectId,appKey:'00'.repeat(32),address:user,publicKey:userPublic}),/ORBIT_APP_KEY_INVALID/);
 const other=clientFor(server.port,'http://127.0.0.1:5192'),hello=await other.connect();other.trust(hello.nodeId);
 await assert.rejects(()=>other.request('orbitChallenge',{projectId,appKey,address:user,publicKey:userPublic}),/ORBIT_ORIGIN_DENIED/);
 other.close();
 await peer.request('orbitRemove',{token:session.token,collection:'profile',id:'me'});
 await assert.rejects(()=>peer.request('orbitGet',{token:session.token,collection:'profile',id:'me'}),/ORBIT_RECORD_NOT_FOUND/);
});

test('Orbit projects survive a node restart and remain unavailable without operator auth',async t=>{
 const directory=await temp(t),store=await new PeerStore({directory,quotaBytes:64*1024**2}).init();
 let server=await startPeerServer({store,origins:['http://127.0.0.1:5191']});
 const peer=await ownerPeer(server,store);
 const created=await peer.request('orbitProjectCreate',{name:'Persistent',owner,appOrigin:'http://127.0.0.1:5191'});
 peer.close();await server.close();
 const restored=await new PeerStore({directory,quotaBytes:64*1024**2}).init();
 server=await startPeerServer({store:restored,origins:['http://127.0.0.1:5191']});
 t.after(async()=>{await server.close();});
 const next=clientFor(server.port),hello=await next.connect();next.trust(hello.nodeId);
 await assert.rejects(()=>next.request('orbitProjectList',{}),/ORBIT_OPERATOR_REQUIRED/);
 const token=JSON.parse(await fs.readFile(restored.grantPath,'utf8')).token;await next.request('auth',{token});
 const list=await next.request('orbitProjectList',{});
 assert.equal(list.projects.length,1);assert.equal(list.projects[0].id,created.project.id);
 next.close();
});
