"""Incremental import: preserve the existing scene, backgrounds, video and Rovi clips."""
import json
from import_holopix_delivery import OUT,render_set,render_sentries

def main():
    path=OUT/'delivery-manifest.json'
    manifest=json.loads(path.read_text(encoding='utf-8'))
    cast=render_set('Guardian','Cast','BOSS攻击',
        [0,2,4,6,8,10,12,14,16,17,18,19,20,22,23,29,31,33,36,39,42],
        .85,False,base_indices=list(range(5)))
    manifest['animations']=[cast if e['actor']=='Guardian' and e['state']=='Cast' else e
                            for e in manifest['animations'] if e['actor']!='Sentry']
    manifest['animations'].extend(render_sentries())
    manifest['notes']=[s for s in manifest.get('notes',[]) if not s.startswith('施法/')]
    manifest['notes'].append('BOSS施法已接入攻击包；小怪待机、移动、攻击、受击、死亡专用序列已接入。')
    path.write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    print('Updated Cast and all five Sentry states. Existing scene and Rovi animations retained.')

if __name__=='__main__':main()
