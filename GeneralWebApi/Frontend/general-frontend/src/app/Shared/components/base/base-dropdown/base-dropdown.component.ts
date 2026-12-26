// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/base/base-dropdown/base-dropdown.component.ts
import {
  Component,
  Input,
  Output,
  EventEmitter,
  OnInit,
  OnDestroy,
  HostListener,
  ElementRef,
  ViewChild,
  inject,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  ConnectedPosition,
  OverlayModule,
  ScrollStrategyOptions,
} from '@angular/cdk/overlay';

export interface DropdownItem {
  label?: string;
  value?: unknown;
  icon?: string;
  disabled?: boolean;
  divider?: boolean;
  danger?: boolean;
  onClick?: () => void;
  children?: DropdownItem[];
}

export type DropdownPlacement =
  | 'bottom'
  | 'top'
  | 'left'
  | 'right'
  | 'bottom-start'
  | 'bottom-end'
  | 'top-start'
  | 'top-end';
export type DropdownTrigger = 'click' | 'hover' | 'manual';

@Component({
  selector: 'app-base-dropdown',
  standalone: true,
  imports: [CommonModule, OverlayModule],
  templateUrl: './base-dropdown.component.html',
  styleUrls: ['./base-dropdown.component.scss'],
})
export class BaseDropdownComponent implements OnInit, OnDestroy {
  @Input() items: DropdownItem[] = [];
  @Input() trigger: DropdownTrigger = 'click';
  @Input() placement: DropdownPlacement = 'bottom-start';
  @Input() disabled = false;
  @Input() triggerText = '';
  @Input() triggerIcon = '';
  @Input() ariaLabel = '';
  @Input() size: 'small' | 'medium' | 'large' = 'medium';
  @Input() customClass = '';
  @Input() offset = 8;

  @Output() itemClick = new EventEmitter<DropdownItem>();
  @Output() openChange = new EventEmitter<boolean>();

  @ViewChild('triggerElement') triggerElement!: ElementRef;
  @ViewChild('dropdownMenu') dropdownMenu!: ElementRef;

  isOpen = false;
  dropdownId = `dropdown-${Math.random().toString(36).slice(2, 11)}`;

  /** Reposition the menu on scroll; it is rendered outside the page flow */
  scrollStrategy = inject(ScrollStrategyOptions).reposition();

  private hoverTimeout?: number;

  ngOnInit(): void {
    if (this.trigger === 'manual') {
      // Manual control, no event listeners needed
      return;
    }
  }

  ngOnDestroy(): void {
    if (this.hoverTimeout) {
      clearTimeout(this.hoverTimeout);
    }
  }

  onOutsideClick(event: MouseEvent): void {
    // A click on the trigger is handled by toggle()
    if (!this.triggerElement.nativeElement.contains(event.target as Node)) {
      this.close();
    }
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isOpen) {
      this.close();
      this.triggerElement.nativeElement.focus();
    }
  }

  toggle(): void {
    if (this.disabled) return;
    if (this.isOpen) {
      this.close();
    } else {
      this.open();
    }
  }

  open(): void {
    if (this.disabled || this.isOpen) return;
    this.isOpen = true;
    this.openChange.emit(true);
  }

  close(): void {
    if (!this.isOpen) return;
    this.isOpen = false;
    this.openChange.emit(false);
  }

  onTriggerClick(): void {
    if (this.trigger === 'click') {
      this.toggle();
    }
  }

  /** Open with the keyboard and move the focus into the menu */
  onTriggerKeydown(event: Event): void {
    if (event.target !== event.currentTarget) return;
    event.preventDefault();
    this.onTriggerClick();
    setTimeout(() => this.moveFocus(1));
  }

  onMenuKeydown(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      this.moveFocus(event.key === 'ArrowDown' ? 1 : -1);
    } else if (event.key === 'Tab') {
      this.close();
      this.triggerElement.nativeElement.focus();
    }
  }

  onTriggerMouseEnter(): void {
    if (this.trigger === 'hover') {
      if (this.hoverTimeout) {
        clearTimeout(this.hoverTimeout);
      }
      this.open();
    }
  }

  onTriggerMouseLeave(): void {
    if (this.trigger === 'hover') {
      this.hoverTimeout = window.setTimeout(() => {
        this.close();
      }, 150);
    }
  }

  onMenuMouseEnter(): void {
    if (this.trigger === 'hover') {
      if (this.hoverTimeout) {
        clearTimeout(this.hoverTimeout);
      }
    }
  }

  onMenuMouseLeave(): void {
    if (this.trigger === 'hover') {
      this.close();
    }
  }

  onItemClick(item: DropdownItem, event: Event): void {
    event.stopPropagation();
    if (item.disabled || item.divider) return;

    if (item.onClick) {
      item.onClick();
    }

    this.itemClick.emit(item);
    this.close();
  }

  get dropdownClass(): string {
    const classes = [
      'dropdown-menu',
      this.size !== 'medium' ? this.size : '',
      this.customClass,
    ].filter(Boolean);
    return classes.join(' ');
  }

  get triggerClass(): string {
    const classes = [
      'dropdown-trigger',
      this.triggerIcon && !this.triggerText ? 'icon-only' : '',
      this.size !== 'medium' ? this.size : '',
      this.isOpen ? 'open' : '',
      this.disabled ? 'disabled' : '',
    ].filter(Boolean);
    return classes.join(' ');
  }

  /** Preferred position first, then the opposite side if there is no room */
  get positions(): ConnectedPosition[] {
    const [side, align = 'center'] = this.placement.split('-');
    if (side === 'left' || side === 'right') {
      const opposite = side === 'left' ? 'right' : 'left';
      return [this.sidePosition(side), this.sidePosition(opposite)];
    }
    const x = (align === 'center' ? 'center' : align) as
      | 'start'
      | 'center'
      | 'end';
    const below: ConnectedPosition = {
      originX: x,
      originY: 'bottom',
      overlayX: x,
      overlayY: 'top',
      offsetY: 4,
    };
    const above: ConnectedPosition = {
      originX: x,
      originY: 'top',
      overlayX: x,
      overlayY: 'bottom',
      offsetY: -4,
    };
    return side === 'top' ? [above, below] : [below, above];
  }

  private sidePosition(side: 'left' | 'right'): ConnectedPosition {
    const left = side === 'left';
    return {
      originX: left ? 'start' : 'end',
      originY: 'top',
      overlayX: left ? 'end' : 'start',
      overlayY: 'top',
      offsetX: left ? -4 : 4,
    };
  }

  private moveFocus(step: 1 | -1): void {
    const items = Array.from(
      this.dropdownMenu?.nativeElement.querySelectorAll(
        '[role=menuitem][tabindex="0"]'
      ) ?? []
    ) as HTMLElement[];
    const index = items.indexOf(document.activeElement as HTMLElement);
    items[(index + step + items.length) % items.length]?.focus();
  }
}
