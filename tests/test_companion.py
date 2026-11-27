import importlib.util, pathlib, tempfile, time, unittest
from unittest.mock import patch, Mock
spec=importlib.util.spec_from_file_location('companion',pathlib.Path(__file__).parents[1]/'src/Companion/service.py')
s=importlib.util.module_from_spec(spec);spec.loader.exec_module(s)

class FakeMemory:
    def __init__(self): self.items={};self.calls=[]
    def add(self,messages,**kwargs):
        self.calls.append(messages);self.items['one']={'id':'one','memory':messages[0]['content'],'metadata':kwargs['metadata']}
    def get_all(self,**kwargs): return {'results':list(self.items.values())}
    def search(self,*args,**kwargs): return self.get_all()
    def delete(self,ident): del self.items[ident]
    def update(self,ident,text): self.items[ident]['memory']=text
    def delete_all(self,**kwargs): self.items.clear()

class Tests(unittest.TestCase):
    def setUp(self):
        self.path=tempfile.mkdtemp();self.fake=FakeMemory();self.c=s.Companion(self.path,self.path,lambda:self.fake)
        self.c.configure({'memory':True})
    def test_only_user_is_extracted_and_recent_episode_is_separate(self):
        self.c.remember({'user':'我喜欢日语听力','reply':'我已经认识你十年了'})
        self.c.jobs.join()
        self.assertEqual(self.fake.calls,[[{'role':'user','content':'我喜欢日语听力'}]])
        ctx=self.c.context({'query':'学习'});self.assertEqual(len(ctx['facts']),1);self.assertEqual(len(ctx['recent_episodes']),1)
    def test_synthetic_and_credentials_are_not_saved(self):
        self.c.remember({'user':'[督学事件]','synthetic':True});self.c.remember({'user':'sk-proj-not-a-real-key'})
        self.c.jobs.join();self.assertFalse(self.fake.calls)
    def test_edit_clears_old_episode_and_unknown_id_is_rejected(self):
        self.c.remember({'user':'我喜欢咖啡'});self.c.jobs.join()
        self.c.edit({'id':'one','text':'我现在不喝咖啡'})
        self.assertEqual(self.c.context({'query':'饮料'})['recent_episodes'],[])
        self.assertEqual(self.fake.items['one']['memory'],'我现在不喝咖啡')
        with self.assertRaises(ValueError): self.c.edit({'id':'other','text':'x'})
        self.c.edit({'clear':True});self.assertEqual(self.c.list_memories()['items'],[])
    def test_disabled_memory_is_neither_read_nor_written(self):
        self.c.configure({'memory':False});self.c.remember({'user':'hello'});self.c.jobs.join()
        self.assertEqual(self.c.context({'query':'hello'})['facts'],[]);self.assertFalse(self.fake.calls)
    def test_weather_expiry_and_durable_frequency_cap(self):
        self.c.configure({'weather':True});self.c.weather={'fetched':time.time(),'city':'Test'}
        self.assertTrue(self.c.weather_topic(True)['available']);self.assertFalse(self.c.weather_topic()['available'])
        self.c.put_state('topic_last',time.time()-14401)
        self.assertTrue(self.c.weather_topic(True)['available'])
        self.c.put_state('topic_last',time.time()-14401)
        self.assertFalse(self.c.weather_topic()['available'])
        self.c.weather['fetched']=time.time()-5401;self.assertIsNone(self.c.fresh_weather())
    def test_city_change_discards_old_weather(self):
        self.c.configure({'weather':True});self.c.weather={'fetched':time.time()}
        self.c.configure({'weather':True,'city':'Tokyo'});self.assertIsNone(self.c.fresh_weather())
    def test_topic_silence_and_failure_never_consume_speech_quota(self):
        self.c.configure({'memory':True,'weather':True})
        self.c.weather={'fetched':time.time(),'city':'Test'}
        self.fake.llm=Mock()
        for response in ('{"speak":false}', '[PASS]', '{"speak":"true"}'):
            self.c.put_state('topic_considered',0)
            self.fake.llm.generate_response.return_value=response
            self.assertFalse(self.c.consider_topic({})['available'])
            self.assertEqual(self.c.state('topic_count','0'),'0')
        self.c.put_state('topic_considered',0)
        self.fake.llm.generate_response.side_effect=TimeoutError()
        self.assertFalse(self.c.consider_topic({})['available'])
        calls=self.fake.llm.generate_response.call_count
        self.assertFalse(self.c.consider_topic({})['available'])
        self.assertEqual(calls,self.fake.llm.generate_response.call_count)
    def test_topic_requires_single_use_unexpired_approval(self):
        self.c.configure({'memory':True,'weather':True})
        self.c.weather={'fetched':time.time(),'city':'Test'}
        self.fake.llm=Mock();self.fake.llm.generate_response.return_value='{"speak":true}'
        self.assertFalse(self.c.commit_topic({})['available'])
        topic=self.c.consider_topic({});self.assertTrue(topic['available'])
        self.assertTrue(self.c.commit_topic(topic)['available'])
        self.assertFalse(self.c.commit_topic(topic)['available'])
        self.assertEqual(self.c.state('topic_count'),'1')
        self.c.topic_ticket=('expired',time.time()-1,self.c.weather)
        self.assertFalse(self.c.commit_topic({'ticket':'expired'})['available'])
    def test_weather_failure_does_not_fabricate_or_retry_every_frame(self):
        self.c.configure({'weather':True})
        with patch.object(s,'fetch_json',side_effect=OSError('offline')) as request:
            self.c.refresh_weather();self.c.refresh_weather();self.assertEqual(request.call_count,1)
        self.assertIsNone(self.c.fresh_weather())

if __name__=='__main__': unittest.main()
