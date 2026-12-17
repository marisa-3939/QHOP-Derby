using System;
using System.Collections.Generic;
using System.Linq;

namespace QHop.Sky
{
    // A profile lives for the horse's entire run of consecutive races.
    [Serializable]
    public sealed class DerbyHorse
    {
        public int id, shape, weight, power;
        public string name;
        public HorseConfig body;
        public float coatBulk;
        public int SprintSeconds => 50 + power * 5;
        public int RechargeSeconds => 11 + power * 2;

        internal DerbyHorse(int id, string name, int seed, int shape, int weight, int power)
        {
            this.id = id;
            this.name = name;
            this.shape = shape;
            this.weight = weight;
            this.power = power;

            // Keep individual variation correlated, but stay close to the strongHold
            // rig. Hoof friction and motor strength still use the training baseline.
            var genes = HorseGenetics.Generate(seed);
            var (outline, length, leg) = shape switch {
                0 => (.90f, .999f, .9996f),   // compact
                1 => (1f, 1f, 1f),            // standard
                2 => (.95f, 1.0012f, 1.0008f), // long
                _ => (1.11f, 1.0004f, 1f)      // broad
            };
            // A large change to the hip spacing or stride can prevent recovery.
            // Use the full outline on the skin and a narrow range on the joints.
            coatBulk = outline + .16f * (genes.bulk - 1f);
            body = new HorseConfig {
                seed = seed,
                bulk = 1f + .02f * (coatBulk - 1f),
                bodyLength = length + .0024f * (genes.bodyLength - 1f),
                frontLength = leg + .0016f * (genes.frontLength - 1f),
                backLength = leg + .0016f * (genes.backLength - 1f)
            };
            float reference = 450f * body.bulk * body.bodyLength;
            body.massKg = reference * (1f + .004f * (weight - 1));
            body.Clamp();
        }
    }

    public sealed class DerbyRoster
    {
        const int Count = 8;
        public readonly DerbyHorse[] Horses = new DerbyHorse[Count];
        public readonly int Seed;
        int serial, round;

        public DerbyRoster(int seed)
        {
            Seed = seed;
            Refill(new bool[Count]);
        }

        // Same column streams and Fisher-Yates draws as docs/horse-design/index.html.
        // Columns 1 and 2 belong to the offline tactics prototype.
        sealed class Stream
        {
            uint state;
            public Stream(int seed, uint salt) => state = unchecked((uint)seed ^ salt * 0x9e3779b9u);
            public int Next(int count)
            {
                unchecked {
                    state += 0x6d2b79f5u;
                    uint v = (state ^ (state >> 15)) * (1u | state);
                    v ^= v + (v ^ (v >> 7)) * (61u | v);
                    return (int)(((ulong)(v ^ (v >> 14)) * (uint)count) >> 32);
                }
            }
            public void Shuffle(List<int> items)
            {
                for (int i = items.Count - 1; i > 0; i--) {
                    int j = Next(i + 1);
                    (items[i], items[j]) = (items[j], items[i]);
                }
            }
        }

        public void Refill(bool[] keep)
        {
            int seed = unchecked(Seed + 7919 * round++);
            var retained = Horses.Where((h, i) => keep[i]).ToArray();
            int[] Draw(uint salt, int types, Func<DerbyHorse, int> value)
            {
                var rng = new Stream(seed, salt);
                var bag = new List<int>();
                while (bag.Count < Count) {
                    var cycle = Enumerable.Range(0, types).ToList();
                    rng.Shuffle(cycle);
                    bag.AddRange(cycle);
                }
                // Reserve qualifiers first, even when all three have the same tier.
                foreach (var h in retained) bag.Remove(value(h));
                int needed = Count - retained.Length;
                bag.RemoveRange(needed, bag.Count - needed);
                rng.Shuffle(bag);
                return bag.ToArray();
            }
            var shapes = Draw(3, 4, h => h.shape);
            var weights = Draw(4, 3, h => h.weight);
            var powers = Draw(5, 3, h => h.power);
            var bodies = new Stream(seed, 6);
            var names = new Stream(seed, 7);
            // Draw both halves without replacement. Also avoid reusing the departing
            // horses' names in the very next race.
            var previous = Horses.Where(h => h != null).Select(h => h.name).ToArray();
            List<int> Words(string[] words, bool first)
            {
                var pool = Enumerable.Range(0, words.Length).Where(i => !previous.Any(n =>
                    first ? n.StartsWith(words[i], StringComparison.Ordinal) :
                            n.EndsWith(words[i], StringComparison.Ordinal))).ToList();
                names.Shuffle(pool);
                return pool;
            }
            var starts = Words(Prefix, true);
            var ends = Words(Suffix, false);
            for (int i = 0, j = 0; i < Count; i++) {
                if (keep[i]) continue;
                string name = Prefix[starts[j]] + Suffix[ends[j]];
                Horses[i] = new DerbyHorse(++serial, name, bodies.Next(int.MaxValue),
                    shapes[j], weights[j], powers[j]);
                j++;
            }
        }

        // At most nine katakana per name. Names never consume body or course draws.
        static readonly string[] Prefix = {
            "アサヒ", "サクラ", "ツキノ", "ユキノ", "ナツノ", "ホシノ", "ハルノ", "ミナモ",
            "アオイ", "アカネ", "ヒカリ", "コハク", "カエデ", "ハヤテ", "コガネ", "ミズキ",
            "スカイ", "ブルー", "スノー", "ルナ", "ミント", "サニー", "リトル", "シルバー",
            "ラッキー", "ロイヤル", "ネオン", "クリア", "マリン", "ハニー", "レモン", "ココア"
        };
        static readonly string[] Suffix = {
            "ウイング", "スター", "コメット", "レイ", "ライト", "ムーン", "フレア", "シャイン",
            "リボン", "ベル", "ローズ", "ハート", "ティアラ", "クラウン", "エース", "キング",
            "ステップ", "リズム", "ワルツ", "ビート", "ダンサー", "メロディ", "マーチ", "ソング",
            "アロー", "ダッシュ", "スパーク", "ブリーズ", "ストーム", "ウェーブ", "ロケット", "ミラージュ"
        };
    }
}
