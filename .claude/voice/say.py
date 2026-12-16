import sys, numpy as np, soundfile as sf
from kokoro import KPipeline
# usage: say.py <text file> <out.wav>
text = open(sys.argv[1]).read()
pipe = KPipeline(lang_code='a')
segs = [np.asarray(a) for _, _, a in pipe(text, voice='af_nicole', speed=1.125)]
sf.write(sys.argv[2], np.concatenate(segs), 24000)
