# Sky Island Derby race sound

The 12 hoof strikes and three impacts are original procedural sounds made for QHOP Derby.
Rebuild those 15 clips using Python 3, NumPy and SciPy with
`python tools/sky_islands/render_race_sfx.py`.

Dazed.wav comes from the supplied Onoma-Dizzy03-mp3.zip, track
Onoma-Dizzy03-4(Slow-Short).mp3. Trimmed quiet padding and adjusted tempo
to fit the 1.5 second broadcast cue. Reimport with FFmpeg from the extracted folder.

```sh
ffmpeg -i "Onoma-Dizzy03-4(Slow-Short).mp3" -af "atrim=start=0.096:end=1.775,asetpts=PTS-STARTPTS,atempo=1.13,afade=t=out:st=1.455:d=0.03" -ar 48000 -ac 1 -c:a pcm_s16le Dazed.wav
```
