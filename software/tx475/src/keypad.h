#pragma once
#include <stdint.h>
#include <stdbool.h>

#define KEYPAD_ADDR 0x20
#define ALL_KEYS 0x1ffu
#define CHORD_1_7 0x41u

/* Bit zero is the upper left dome when viewed from the copper side. */
static inline uint16_t keypad_decode(uint16_t raw)
{
    static const uint8_t bits[9] = {5, 6, 1, 7, 3, 0, 9, 8, 2};
    uint16_t down = 0;
    for (int i = 0; i < 9; i++)
        if (!(raw & (1u << bits[i]))) down |= 1u << i;
    return down;
}

struct trial {
    uint16_t singles, interrupts;
    bool chord;
};

static inline void record_keys(struct trial *t, uint16_t prev, uint16_t now, bool irq_ok)
{
    if (!prev && now && !(now & (now - 1))) {
        t->singles |= now;
        if (irq_ok) t->interrupts |= now;
    }
    if (now == CHORD_1_7) t->chord = true;
}

int keypad_init(void);
int keypad_read(uint16_t *raw);
int keypad_pending(void);
