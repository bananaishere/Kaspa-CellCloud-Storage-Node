import fs from 'node:fs/promises';
import path from 'node:path';
import {createInterface} from 'node:readline';
import WebSocket from 'ws';
import {operatorTemplate} from '../protocol/operator-template.js';
import {validateOperatorConfig} from '../peer/operator-config.mjs';
import {PeerStore} from '../peer/store.mjs';
import {acquireNodeLock} from '../peer/node-lock.mjs';
import {diagnoseOperator} from '../peer/operator-doctor.mjs';
import {isDigest} from '../protocol/integrity.js';
import {validateManifest} from '../protocol/manifest.js';
import {peerUrl} from '../protocol/wire.js';
import {PeerClient} from '../src/peer-client.js';
import {publicationCopies} from '../src/peer-replica-status.js';
import {mailSettings,startMail,checkMail} from './mail.mjs';
import {normalizeHostname,publicSettingsError} from './public-settings.mjs';

const publicOrigins=[
 'https://kaspacell.cloud',
];
const publicViewerOrigins=['https://{site}.kaspacell.cloud'];
const input=createInterface({input:process.stdin,crlfDelay:Infinity});
let inputClosed=false;
let closeMail=async()=>{};
const stop=async()=>{await closeMail();process.emit('SIGTERM');};
input.once('close',()=>{inputClosed=true;if(process.listenerCount('SIGTERM'))void stop();});
const [command]=process.argv.slice(2);
const options=JSON.parse((await input[Symbol.asyncIterator]().next()).value);
const {isPublic,quotaGiB,port,folder,uploads}=options;
const name=String(options.name??'').trim();
const hostname=normalizeHostname(options.hostname);
if(isPublic){
 const publicError=publicSettingsError({name,hostname:options.hostname});
 if(publicError)throw Error(publicError.code+': '+publicError.message);
}
if(!Number.isInteger(quotaGiB)||quotaGiB<1||quotaGiB>1024||!path.isAbsolute(folder))throw Error('INVALID_STORAGE_SETTINGS');

const url=isPublic?`wss://${hostname}/peer`:`ws://127.0.0.1:${port}/peer`;
const state=path.resolve(folder,isPublic?'public-testnet':'private-testnet');
const mailPort=Number.isInteger(options.mailPort)&&options.mailPort>=1024&&options.mailPort<=65535&&options.mailPort!==port?options.mailPort:(port<65535?port+1:port-1);
const mail=['prepare','start','diagnose','check-mail'].includes(command)?mailSettings({...options,hostname,name,mailPort},state):null;
const configFile=path.join(state,'node.json');
const local={...operatorTemplate(),port,quotaBytes:quotaGiB*1024**3,data:path.join(state,'storage'),logFile:path.join(state,'logs','node.log'),
 publicUrl:url,reverseProxyTls:isPublic,publicUploads:{enabled:isPublic&&uploads===true}};
if(isPublic){local.origins=publicOrigins;local.viewerOrigins=publicViewerOrigins;}
const config=validateOperatorConfig(local,{directory:state});
const readSettings=()=>fs.readFile(configFile,'utf8').then(JSON.parse,error=>{if(error.code!=='ENOENT')throw error;return null;});
async function writeSettings(settings){
 validateOperatorConfig(settings,{directory:state});
 await fs.mkdir(state,{recursive:true});
 const next=`${configFile}.${process.pid}.tmp`;
 try{await fs.writeFile(next,JSON.stringify(settings,null,2)+'\n',{flag:'wx'});await fs.rename(next,configFile);}
 finally{await fs.rm(next,{force:true});}
}
async function withStoppedStore(action){
 const lock=path.resolve(config.data,config.network,'node.lock');let handle;
 try{handle=await acquireNodeLock(lock);}
 catch{throw Error('NODE_MUST_BE_STOPPED');}
 let store;
 try{store=await new PeerStore({directory:config.data,network:config.network,quotaBytes:Math.max(config.quotaBytes,1024**4),rpc:null,publicUploads:config.publicUploads,blockedAuthors:config.blockedAuthors}).init();return await action(store);}
 finally{store?.close();await handle?.release();}
}

if(command==='list-publications'){
 const result=await withStoppedStore(async store=>{
  const publications=[...store.jobs.values()].map(job=>({id:job.id,root:job.update?.rootManifestId||job.id,name:job.name,state:job.state,sizeBytes:store.metadata(job).sizeBytes,createdAt:job.createdAt,transactionId:job.transactionId||null}));
  publications.sort((a,b)=>b.createdAt-a.createdAt);
  return {publications,removed:[...store.removed].length};
 });
 console.log(JSON.stringify(result));
}else if(command==='remove-publication'){
 if(!isDigest(options.manifestId))throw Error('MANIFEST_ID_REQUIRED');
 const result=await withStoppedStore(store=>store.remove(options.manifestId));
 console.log(JSON.stringify(result));
}else if(command==='prepare'){
 const existing=await readSettings();
 local.expectedNodeId=existing?.expectedNodeId??null;
 local.peers=existing?.peers??[];
 local.rpcUrl=existing?.rpcUrl??'';
 if(isPublic&&existing){
  local.origins=[...new Set([...publicOrigins,...existing.origins])];
  local.viewerOrigins=[...new Set([...publicViewerOrigins,...(existing.viewerOrigins??[])])];
 }
 await writeSettings(local);
 if(isPublic){
  const routes=mail?`\thandle /kasmail/v1/* {\n\t\treverse_proxy 127.0.0.1:${mail.port}\n\t}\n\thandle {\n\t\treverse_proxy 127.0.0.1:${port}\n\t}`:`\treverse_proxy 127.0.0.1:${port}`;
  await fs.writeFile(path.join(state,'Caddyfile'),`{\n\tadmin off\n\tskip_install_trust\n}\n${hostname} {\n${routes}\n}\n`);
 }
 console.log(JSON.stringify({state,configFile,url}));
}else if(command==='diagnose'){
 const pinned=await readSettings();
 const localReport=await diagnoseOperator({...config,expectedNodeId:pinned.expectedNodeId??null,publicUrl:`ws://127.0.0.1:${port}/peer`});
 let publicReachable=false;
 if(isPublic){
  try{const result=await diagnoseOperator({...config,expectedNodeId:localReport.nodeId});publicReachable=result.signedHandshake;}
  catch{ /* a local success does not prove TLS or public reachability */ }
 }
 const profile={version:1,networkId:'testnet-10',name,url,nodeId:localReport.nodeId};
 if(pinned.expectedNodeId&&pinned.expectedNodeId!==profile.nodeId)throw Error('CONFIGURED_NODE_IDENTITY_MISMATCH');
 if(!pinned.expectedNodeId){
  pinned.expectedNodeId=profile.nodeId;
  await writeSettings(pinned);
 }
 console.log(JSON.stringify({profile,publicReachable,quotaBytes:localReport.quotaBytes,replication:localReport.replication}));
}else if(command==='check-mail'){
 if(!mail)throw Error('MAIL_SERVICE_DISABLED');
 let profile,publicReachable=false;
 try{profile=await checkMail(mail,state,{local:true});}catch{}
 if(profile){try{await checkMail(mail,state);publicReachable=true;}catch{}}
 console.log(JSON.stringify({localReady:Boolean(profile),publicReachable,...(publicReachable?{profile}:{})}));
}else if(command==='replica-settings'||command==='save-replica-settings'){
 if(!isPublic)throw Error('REPLICATION_REQUIRES_PUBLIC_MODE');
 const settings=await readSettings()||local;
 if(command==='save-replica-settings'){
  settings.peers=options.peers;
  if(Object.hasOwn(options,'rpcUrl'))settings.rpcUrl=options.rpcUrl;
  const {peers}=validateOperatorConfig(settings,{directory:state});
  if(peers.some(peer=>!peer.url.startsWith('wss:')||peer.url===peerUrl(url)))throw Error('REPLICATION_REQUIRES_ANOTHER_WSS_NODE');
  settings.peers=peers;
  await writeSettings(settings);
 }
 console.log(JSON.stringify({peers:settings.peers||[],rpcUrl:settings.rpcUrl||''}));
}else if(command==='replica-copy'){
 const manifestId=options.manifestId;
 if(!isPublic||!isDigest(manifestId))throw Error('REPLICATION_MANIFEST_ID_REQUIRED');
 const settings=await readSettings();
 const active=validateOperatorConfig(settings,{directory:state});
 const peer=new PeerClient({url:`ws://127.0.0.1:${active.port}/peer`,network:active.network,pin:active.expectedNodeId||'',timeoutMs:7000,
  socketFactory:value=>new WebSocket(value,{headers:{Origin:active.origins[0]}})});
 try{
  const hello=await peer.connect();
  const publication=await peer.request('manifest',{manifestId});
  const metadata=validateManifest(publication.manifest,manifestId);
  const result=await peer.request('publicationStatus',{manifestId});
  console.log(JSON.stringify(publicationCopies(result,{id:manifestId,network:active.network,nodeId:hello.nodeId,transactionId:publication.transactionId},metadata,active.peers)));
 }finally{peer.close();}
}else if(command==='start'){
 if(mail)closeMail=await startMail(mail,state);
 process.argv=[process.execPath,'peer/cli.mjs','--config',configFile];
 await import('../peer/cli.mjs');
 if(inputClosed)await stop();
}else throw Error('UNKNOWN_DESKTOP_COMMAND');
if(command!=='start')input.close();
