import { Component, computed, input } from '@angular/core';

@Component({
  selector: 'll-user-avatar',
  template: `
    <span
      [class]="sizeClasses()"
      class="inline-flex shrink-0 items-center justify-center rounded-full bg-gradient-to-br from-[#6C5CE7] to-[#F5A623] font-bold text-white shadow-xs select-none"
      aria-hidden="true"
    >
      {{ initials() }}
    </span>
  `,
})
export class UserAvatar {
  readonly name = input.required<string>();
  readonly size = input<'sm' | 'md' | 'lg'>('md');

  protected readonly initials = computed(() => {
    const parts = this.name().trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) {
      return 'LL';
    }
    if (parts.length === 1) {
      return parts[0].slice(0, 2).toUpperCase();
    }
    return `${parts[0][0]}${parts[1][0]}`.toUpperCase();
  });

  protected readonly sizeClasses = computed(() => {
    switch (this.size()) {
      case 'sm':
        return 'h-8 w-8 text-xs';
      case 'lg':
        return 'h-20 w-20 text-2xl';
      default:
        return 'h-10 w-10 text-sm';
    }
  });
}
