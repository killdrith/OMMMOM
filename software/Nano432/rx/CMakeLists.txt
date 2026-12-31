#
# Copyright (c) 2025 Nordic Semiconductor ASA
#
# SPDX-License-Identifier: LicenseRef-Nordic-5-Clause
#

cmake_minimum_required(VERSION 3.20.0)

find_package(Zephyr REQUIRED HINTS $ENV{ZEPHYR_BASE})
project(hid-mouse)

include(${ZEPHYR_BASE}/samples/subsys/usb/common/common.cmake)
FILE(GLOB app_sources ${CMAKE_CURRENT_SOURCE_DIR}/src/*.c)
target_sources(app PRIVATE ${app_sources})


# Only this receiver has a single immutable drive. Advertise write protection
# in both SCSI MODE SENSE formats without editing the installed Zephyr SDK.
set(usb_target subsys__usb__device_next)
set(class_dir "${ZEPHYR_BASE}/subsys/usb/device_next/class")
get_target_property(usb_sources ${usb_target} SOURCES)
list(FILTER usb_sources EXCLUDE REGEX "usbd_msc_scsi[.]c$")
file(READ "${class_dir}/usbd_msc_scsi.c" scsi)
string(REPLACE "r.device_specific_parameter = 0x00;" "r.device_specific_parameter = 0x80;" scsi "${scsi}")
string(REGEX MATCHALL "r[.]device_specific_parameter = 0x80" wp "${scsi}")
list(LENGTH wp wp_count)
if(NOT wp_count EQUAL 2)
  message(FATAL_ERROR "Check Zephyr SCSI mode sense implementation")
endif()
file(WRITE "${CMAKE_CURRENT_BINARY_DIR}/readonly_scsi.c" "${scsi}")
set_property(TARGET ${usb_target} PROPERTY SOURCES "${usb_sources};${CMAKE_CURRENT_BINARY_DIR}/readonly_scsi.c")
target_include_directories(${usb_target} PRIVATE "${class_dir}")
