const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
test('standalone preview redirects without destroying the document used by pending scripts',()=>{
 const source=fs.readFileSync(path.resolve(__dirname,'../../wwwroot/parent/parent-preview-bootstrap.js'),'utf8');let redirected;
 const window={stop(){throw Error('Do not stop and replace the document')}};window.parent=window;
 const location={pathname:'/parent/parent-dashboard.html',search:'?test=1',hash:'#section',replace(url){redirected=url}};
 const document={open(){throw Error('Do not destroy the document')}};
 assert.doesNotThrow(()=>vm.runInNewContext(source,{window,document,location}));
 assert.equal(redirected,'parent-preview.html?page=parent-dashboard.html%3Ftest%3D1%23section');
});
