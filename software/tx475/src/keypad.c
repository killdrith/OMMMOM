#include <zephyr/drivers/i2c.h>
#include <zephyr/drivers/gpio.h>
#include <zephyr/sys/byteorder.h>
#include "keypad.h"

static const struct device *const bus = DEVICE_DT_GET(DT_NODELABEL(i2c0));
static const struct gpio_dt_spec irq = GPIO_DT_SPEC_GET(DT_PATH(zephyr_user), int_gpios);

static int pair_read(uint8_t reg, uint16_t *value)
{
    uint8_t data[2];
    int rc = i2c_write_read(bus, KEYPAD_ADDR, &reg, 1, data, sizeof(data));
    if (!rc) *value = sys_get_le16(data);
    return rc;
}

int keypad_init(void)
{
    uint16_t config, polarity;
    if (!device_is_ready(bus) || !gpio_is_ready_dt(&irq)) return -ENODEV;
    int rc = gpio_pin_configure_dt(&irq, GPIO_INPUT);
    if (rc) return rc;
    /* Inspect power-up defaults. Never drive the switch nets. */
    rc = pair_read(6, &config);
    if (rc) return rc;
    rc = pair_read(4, &polarity);
    if (rc) return rc;
    return config == 0xffff && polarity == 0 ? 0 : -EINVAL;
}

int keypad_read(uint16_t *raw)
{
    return pair_read(0, raw);
}

int keypad_pending(void)
{
    return gpio_pin_get_dt(&irq);
}
