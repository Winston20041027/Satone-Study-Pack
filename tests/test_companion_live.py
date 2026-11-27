# Live network tests are opt-in; importing during unittest discovery must be inert.
def main():
    import importlib.util,json,pathlib,tempfile,time
    root=pathlib.Path.cwd()
    spec=importlib.util.spec_from_file_location('service',root/'ModIntegration/Satone-Study-Pack/src/Companion/service.py')
    s=importlib.util.module_from_spec(spec);spec.loader.exec_module(s)
    data=pathlib.Path(tempfile.mkdtemp(prefix='companion-test-',dir=root/'ModIntegration/RegressionAudit'))
    try:
     c=s.Companion(root,data);c.configure({'memory':True,'weather':True})
     m=c.engine();print('Mem0 initialized',flush=True)
     result=m.add([{'role':'user','content':'我每天学习时习惯先练日语听力再做数学，交流时希望提醒简短。'}],user_id='local-user',metadata={'source':'user_statement'})
     items=c.list_memories()['items'];assert items,'No memories extracted'
     print('Extraction OK: '+str(len(items))+' memories',flush=True)
     ctx=c.context({'query':'我希望怎么安排学习？'});assert ctx['facts'],'No retrieval results';print('Semantic retrieval OK',flush=True)
     ident=items[0]['id'];c.edit({'id':ident,'text':'测试用户现在偏好先做数学，再练日语听力。'})
     assert any('先做数学' in r['text'] for r in c.list_memories()['items']);print('Correction OK',flush=True)
     c.edit({'clear':True});assert not c.list_memories()['items'];print('Clear OK',flush=True)
     m.add([{'role':'user','content':'我最近改为只在周末学习。'}],user_id='local-user')
     assert c.list_memories()['items'];print('Writes after history reset OK',flush=True)
     c.edit({'clear':True})
     c.refresh_weather();w=c.fresh_weather();print('IP/weather result: '+ ('fresh city-level data' if w else 'unavailable; quiet fallback'),flush=True)
     print('LIVE CHECKS PASSED',flush=True)
    except Exception as e:
     print('FAILED: '+type(e).__name__,flush=True)
     key=s.read_chat(root).get('API_Key','')
     detail=str(e)
     if key: detail=detail.replace(key,'[REDACTED]')
     print(detail[:1600],flush=True)
     raise SystemExit(1)

if __name__ == '__main__':
    main()
