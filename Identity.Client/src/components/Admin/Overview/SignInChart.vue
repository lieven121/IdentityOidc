<script setup lang="ts">
import type { SignInDayDto } from '@/resources/api-clients/identity-api-client'
import { currentLanguage } from '@/plugins/i18n'

/**
 * Sign-ins per day as stacked SVG bars (succeeded at the base, failed on top), with a legend,
 * a hover tooltip per bar and a table for screen readers. No chart library.
 */
const props = defineProps<{ days: SignInDayDto[] }>()

const { t } = useTranslation('admin-overview')

const width = 560
const height = 200
const top = 12
const bottom = 28
const left = 32
const plotHeight = height - top - bottom

const max = computed(() => {
  const highest = Math.max(1, ...props.days.map((d) => (d.succeeded ?? 0) + (d.failed ?? 0)))
  // A round axis maximum: 1, 2, 5, 10, 20, 50, ...
  const magnitude = 10 ** Math.floor(Math.log10(highest))
  return [1, 2, 5, 10].map((m) => m * magnitude).find((m) => m >= highest) ?? highest
})

const y = (value: number) => top + plotHeight - (value / max.value) * plotHeight
const slot = computed(() => (width - left) / Math.max(1, props.days.length))
const barWidth = computed(() => Math.min(40, slot.value * 0.55))

const dayLabel = (date: Date | undefined, style: 'short' | 'long') =>
  date
    ? new Intl.DateTimeFormat(currentLanguage.value, {
        weekday: style,
        day: 'numeric',
        month: style === 'long' ? 'long' : 'numeric',
        timeZone: 'UTC',
      }).format(new Date(date))
    : ''

const bars = computed(() =>
  props.days.map((day, i) => {
    const succeeded = day.succeeded ?? 0
    const failed = day.failed ?? 0
    const x = left + i * slot.value + (slot.value - barWidth.value) / 2
    const ySucceeded = y(succeeded)
    const yTotal = y(succeeded + failed)
    // 2px gap between the stacked segments.
    const gap = succeeded > 0 && failed > 0 ? 2 : 0
    return {
      key: String(day.date),
      x,
      center: x + barWidth.value / 2,
      label: dayLabel(day.date, 'short'),
      succeeded,
      failed,
      successRect: { y: ySucceeded, h: Math.max(0, top + plotHeight - ySucceeded) },
      failRect: { y: yTotal, h: Math.max(0, ySucceeded - yTotal - gap) },
      tooltip: t('chart.tooltip', {
        day: dayLabel(day.date, 'long'),
        succeeded,
        failed,
      }),
    }
  }),
)

const ticks = computed(() => [0, max.value / 2, max.value])

/** A path with rounded top corners (radius r), flat at the bottom. */
const roundedTop = (x: number, yTop: number, w: number, h: number, r = 4) => {
  if (h <= 0) return ''
  const radius = Math.min(r, h, w / 2)
  return `M${x},${yTop + h}V${yTop + radius}Q${x},${yTop} ${x + radius},${yTop}H${x + w - radius}Q${x + w},${yTop} ${x + w},${yTop + radius}V${yTop + h}Z`
}

const hovered = ref<string | null>(null)
const hoveredBar = computed(() => bars.value.find((b) => b.key === hovered.value) ?? null)
</script>

<template>
  <div class="sign-in-chart">
    <div class="legend" aria-hidden="true">
      <span><i class="swatch succeeded"></i>{{ t('chart.succeeded') }}</span>
      <span><i class="swatch failed"></i>{{ t('chart.failed') }}</span>
    </div>
    <div class="plot">
      <svg :viewBox="`0 0 ${width} ${height}`" role="img" :aria-label="t('chart.label')">
        <g class="grid">
          <template v-for="tick in ticks" :key="tick">
            <line :x1="left" :x2="width" :y1="y(tick)" :y2="y(tick)" />
            <text :x="left - 6" :y="y(tick) + 4" text-anchor="end">{{ tick }}</text>
          </template>
        </g>
        <g
          v-for="bar in bars"
          :key="bar.key"
          class="bar"
          :class="{ dimmed: hovered && hovered !== bar.key }"
          @mouseenter="hovered = bar.key"
          @mouseleave="hovered = null"
        >
          <!-- Hit target: the whole column. -->
          <rect
            :x="bar.center - slot / 2"
            :y="top"
            :width="slot"
            :height="plotHeight"
            fill="transparent"
          />
          <path
            v-if="bar.failed && !bar.succeeded"
            class="failed"
            :d="roundedTop(bar.x, bar.failRect.y, barWidth, bar.failRect.h)"
          />
          <rect
            v-else-if="bar.failed"
            class="failed-fill"
            :x="bar.x"
            :y="bar.failRect.y"
            :width="barWidth"
            :height="bar.failRect.h"
            rx="3"
          />
          <path
            v-if="bar.succeeded"
            class="succeeded"
            :d="
              bar.failed
                ? `M${bar.x},${bar.successRect.y}h${barWidth}v${bar.successRect.h}h${-barWidth}Z`
                : roundedTop(bar.x, bar.successRect.y, barWidth, bar.successRect.h)
            "
          />
          <text class="axis-label" :x="bar.center" :y="height - 8" text-anchor="middle">
            {{ bar.label }}
          </text>
        </g>
      </svg>
      <div
        v-if="hoveredBar"
        class="tooltip"
        :style="{ left: `${(hoveredBar.center / width) * 100}%` }"
        role="presentation"
      >
        {{ hoveredBar.tooltip }}
      </div>
    </div>
    <table class="sr-only">
      <caption>
        {{
          t('chart.label')
        }}
      </caption>
      <thead>
        <tr>
          <th scope="col">{{ t('chart.day') }}</th>
          <th scope="col">{{ t('chart.succeeded') }}</th>
          <th scope="col">{{ t('chart.failed') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="day in days" :key="String(day.date)">
          <th scope="row">{{ dayLabel(day.date, 'long') }}</th>
          <td>{{ day.succeeded }}</td>
          <td>{{ day.failed }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>

<style lang="scss" scoped>
.sign-in-chart {
  --succeeded: var(--p-green-500);
  --failed: var(--p-red-500);
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
}

.legend {
  display: flex;
  gap: 1rem;
  font-size: 0.85rem;
  color: var(--p-text-muted-color);

  span {
    display: inline-flex;
    align-items: center;
    gap: 0.35rem;
  }
}

.swatch {
  width: 0.75rem;
  height: 0.75rem;
  border-radius: 2px;

  &.succeeded {
    background: var(--succeeded);
  }
  &.failed {
    background: var(--failed);
  }
}

.plot {
  position: relative;

  svg {
    display: block;
    width: 100%;
    height: auto;
    overflow: visible;
  }
}

.grid {
  line {
    stroke: var(--p-content-border-color);
    stroke-width: 1;
  }
  text {
    fill: var(--p-text-muted-color);
    font-size: 11px;
  }
}

.bar {
  transition: opacity 0.15s;

  &.dimmed {
    opacity: 0.45;
  }

  .succeeded {
    fill: var(--succeeded);
  }
  .failed,
  .failed-fill {
    fill: var(--failed);
  }
}

.axis-label {
  fill: var(--p-text-muted-color);
  font-size: 11px;
}

.tooltip {
  position: absolute;
  top: 0;
  transform: translate(-50%, -100%);
  padding: 0.35rem 0.6rem;
  border-radius: 6px;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  box-shadow: 0 2px 8px rgb(0 0 0 / 12%);
  font-size: 0.8rem;
  white-space: nowrap;
  pointer-events: none;
}

.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
}
</style>
