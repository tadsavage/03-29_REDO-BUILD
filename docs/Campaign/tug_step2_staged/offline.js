const fs=require('fs'),path=require('path'),cp=require('child_process');const SP=process.argv[2],rsp=process.argv[3],OV=SP+'/overlay';
fs.rmSync(OV,{recursive:true,force:true});fs.mkdirSync(OV);
// the edited copies of existing files
let src=fs.readFileSync(SP+'/apply.js','utf8').replace("if(!DRY)for(const f in out)fs.writeFileSync(f,out[f]);","module.exports=out;");const m={exports:{}};new Function('require','process','module','console',src)(require,process,m,{log(){}});
const map={};let k=0;for(const f in m.exports){const p=OV+'/'+(k++)+'_'+path.basename(f);fs.writeFileSync(p,m.exports[f]);map[f.replace(/\\/g,'/')]=p}
let t=fs.readFileSync(rsp,'utf8').split(/\r?\n/).filter(l=>!/^[-/](analyzer|out|refout|additionalfile|generatedfilesout)/i.test(l));
t=t.map(l=>{const q=l.replace(/"/g,'');return map[q]?'"'+map[q]+'"':l});
const g=SP+'/stage/Assets/_Project/Scripts/Gameplay/Campaign';for(const f of fs.readdirSync(g))t.push('"'+g+'/'+f+'"');
t.push('-out:"'+OV+'/x.dll"');fs.writeFileSync(OV+'/x.rsp',t.join('\n'));console.log(Object.keys(map).length,'replaced',t.length);
