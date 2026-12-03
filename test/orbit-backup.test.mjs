import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import {sdk as k} from '../lab/kaspa/payment.mjs';
import {PeerStore} from '../peer/store.mjs';
import {OrbitStore} from '../peer/orbit-store.mjs';
import {createPeerBackup,restorePeerBackup} from '../peer/backup.mjs';
import {hash} from '../protocol/integrity.js';

const ownerKey=new k.PrivateKey('07'.repeat(32)),owner=ownerKey.toPublicKey().toAddress('testnet').toString();
const userKey=new k.PrivateKey('08'.repeat(32)),user=userKey.toPublicKey().toAddress('testnet').toString();

test('node backup includes Orbit projects, users and encrypted records',async t=>{
 const root=await fs.mkdtemp(path.join(os.tmpdir(),'cellcloud-orbit-backup-'));
 t.after(()=>fs.rm(root,{recursive:true,force:true}));
 const source=path.join(root,'source'),backup=path.join(root,'backup'),restored=path.join(root,'restored');
 const store=await new PeerStore({directory:source,quotaBytes:64*1024**2}).init();
 const orbit=await new OrbitStore(store).init();
 const created=await orbit.createProject({name:'Backup test',owner,appOrigin:'http://127.0.0.1:5191'},{operator:true});
 const project=orbit.projects.get(created.project.id);
 const walletHash=hash(user),now=Date.now(),ciphertext=Buffer.alloc(48,7).toString('base64'),iv=Buffer.alloc(12,3).toString('base64');
 await fs.mkdir(path.join(orbit.directory(project.id),'users'),{recursive:true});
 await fs.writeFile(orbit.userFile(project.id,walletHash),JSON.stringify({version:1,wallet:user,createdAt:now,lastActivityAt:now,records:1,bytes:48})+'\n');
 const recordFile=orbit.recordFile(project.id,walletHash,'profile','me');
 await fs.mkdir(path.dirname(recordFile),{recursive:true});
 await fs.writeFile(recordFile,JSON.stringify({version:1,id:'me',projectId:project.id,wallet:user,collection:'profile',ciphertext,iv,createdAt:now,updatedAt:now})+'\n');
 await orbit.writeProject({...project,stats:{users:1,records:1,bytes:48,lastActivityAt:now},collections:{profile:{records:1,bytes:48,lastActivityAt:now}},updatedAt:now});
 const manifest=await createPeerBackup(source,backup);
 assert.ok(manifest.files.some(file=>file.path.includes('/orbit/projects/')));
 const report=await restorePeerBackup(backup,restored);
 assert.equal(report.orbit.projects,1);assert.equal(report.orbit.users,1);assert.equal(report.orbit.records,1);assert.equal(report.orbit.bytes,48);
 const copy=JSON.parse(await fs.readFile(path.join(restored,'testnet-10','orbit','projects',project.id,'records',walletHash,'profile','me.json'),'utf8'));
 assert.equal(copy.ciphertext,ciphertext);assert.equal(copy.wallet,user);
});
