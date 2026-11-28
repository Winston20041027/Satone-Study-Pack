import importlib.util,json,pathlib,tempfile,threading,unittest
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
spec=importlib.util.spec_from_file_location('companion_api',pathlib.Path(__file__).parents[1]/'src/Companion/service.py')
s=importlib.util.module_from_spec(spec);spec.loader.exec_module(s)

class ApiTests(unittest.TestCase):
    def setUp(self):
        self.root=pathlib.Path(tempfile.mkdtemp(prefix='satone-api-test-'))
        self.config=self.root/'BepInEx/config';self.config.mkdir(parents=True)
    def config_api(self,url='https://api.openai.com/v1/chat/completions',extra=''):
        (self.config/'com.username.chillaimod.cfg').write_text('API_URL = '+url+'\nAPI_Key = test-chat-key\nModelName = test-chat-model\n',encoding='utf-8')
        (self.config/'local.satone.studysupervisor.cfg').write_text('[CompanionAPI]\n'+extra,encoding='utf-8')
        return s.memory_options(self.root)
    def test_normalize(self):
        for url,base in [('https://api.deepseek.com','https://api.deepseek.com'),('https://openrouter.ai/api/v1/chat/completions','https://openrouter.ai/api/v1'),('https://api.siliconflow.cn/v1/embeddings','https://api.siliconflow.cn/v1'),('http://127.0.0.1:8000/v1/','http://127.0.0.1:8000/v1')]:
            self.assertEqual(s.api_base(url),base)
        for url in ['https://x/v1?key=secret','https://user:password@x/v1','file:///tmp/a','http://remote.example/v1','https://x/v1/messages']:
            with self.assertRaises(ValueError):s.api_base(url)
    def test_original_memory_namespace_preserved(self):
        cfg=self.config_api();self.assertEqual(cfg['namespace'],'');self.assertEqual(cfg['embedding_model'],'text-embedding-3-small')
    def test_unknown_provider_requires_embedding_model(self):
        with self.assertRaises(ValueError):self.config_api('https://other.example/v1')
    def test_cross_provider_key_never_reused(self):
        with self.assertRaises(ValueError):self.config_api(extra='EmbeddingUrl = https://other.example/v1\nEmbeddingModel = embedding\n')
        cfg=self.config_api(extra='EmbeddingUrl = https://other.example/v1\nEmbeddingModel = embedding\nEmbeddingKey = test-embedding-key\n')
        self.assertEqual(cfg['embedding_key'],'test-embedding-key');self.assertNotEqual(cfg['namespace'],'')
    def test_changed_model_and_dimensions_use_separate_store(self):
        first=self.config_api(extra='EmbeddingModel = model-a\n')['namespace']
        self.assertNotEqual(first,self.config_api(extra='EmbeddingModel = model-b\n')['namespace'])
        self.assertNotEqual(first,self.config_api(extra='EmbeddingModel = model-a\nEmbeddingDimensions = 1024\n')['namespace'])
    def test_real_mem0_clients_use_configured_routes(self):
        calls=[]
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*args):pass
            def do_POST(self):
                body=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
                calls.append((self.path,self.headers.get('Authorization'),body))
                if self.path.endswith('/embeddings'):payload={'object':'list','data':[{'object':'embedding','index':0,'embedding':[0.1,0.2,0.3]}],'model':'test-embedding','usage':{'prompt_tokens':1,'total_tokens':1}}
                else:payload={'id':'test','object':'chat.completion','created':1,'model':'test-chat-model','choices':[{'index':0,'message':{'role':'assistant','content':'{"facts":[]}'},'finish_reason':'stop'}]}
                data=json.dumps(payload).encode();self.send_response(200);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(data)));self.end_headers();self.wfile.write(data)
        server=ThreadingHTTPServer(('127.0.0.1',0),Handler);threading.Thread(target=server.serve_forever,daemon=True).start()
        try:
            base='http://127.0.0.1:'+str(server.server_port)
            self.config_api(base+'/chat-api/v1/chat/completions','EmbeddingUrl = '+base+'/embed-api/v1/embeddings\nEmbeddingKey = test-embedding-key\nEmbeddingModel = test-embedding\nEmbeddingDimensions = 3\n')
            companion=s.Companion(self.root,self.root/'personal');engine=companion.engine()
            self.assertEqual(engine.embedding_model.embed('test'),[0.1,0.2,0.3])
            self.assertEqual(engine.llm.generate_response(messages=[{'role':'user','content':'test'}]),'{"facts":[]}')
            self.assertEqual([c[0] for c in calls],['/embed-api/v1/embeddings','/chat-api/v1/chat/completions'])
            self.assertEqual([c[1] for c in calls],['Bearer test-embedding-key','Bearer test-chat-key'])
            self.assertNotIn('dimensions',calls[0][2]);self.assertNotIn('store',calls[1][2])
            engine.vector_store.client.close();companion.db.close()
        finally:server.shutdown();server.server_close()

if __name__=='__main__':unittest.main()
