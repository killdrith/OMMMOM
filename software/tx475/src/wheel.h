#pragma once
#include <stdbool.h>
#include <stdint.h>

/* Bits A,B are 1 when grounded. The measured detents alternate 00 and 11. */
struct encoder {
    int last, partial;
    bool aligned;
    unsigned plus, minus, skipped;
};

static inline int wheel_step(struct encoder *s, int ab)
{
    static const int8_t dir[4][4] = {
        {0,1,-1,0}, {-1,0,0,1}, {1,0,0,-1}, {0,-1,1,0}
    };
    bool stop = ab == 0 || ab == 3;
    int prev = s->last;
    s->last = ab;
    if (!s->aligned) {
        s->aligned = stop;
        return 0;
    }
    if ((prev ^ ab) == 3) {
        s->partial = 0;
        s->aligned = stop;
        s->skipped++;
        return 2;
    }
    s->partial += dir[prev][ab];
    if (!stop) return 0;
    int result = s->partial / 2;
    s->partial = 0;
    if (result > 0) s->plus++;
    if (result < 0) s->minus++;
    return result;
}

struct middle {
    int state, candidate;
    int64_t since;
    bool pressed;
};

static inline bool middle_change(struct middle *m, int sample, int64_t now)
{
    if (m->candidate != sample) {
        m->candidate = sample;
        m->since = now;
    }
    if (sample == m->state || now - m->since < 10) return false;
    if (m->state == 0 && sample) m->pressed = true;
    m->state = sample;
    return true;
}
