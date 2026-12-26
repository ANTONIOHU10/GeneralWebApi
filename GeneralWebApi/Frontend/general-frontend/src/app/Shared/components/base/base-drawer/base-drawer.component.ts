// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/base/base-drawer/base-drawer.component.ts
import {
  Component,
  Input,
  Output,
  EventEmitter,
  OnChanges,
  OnDestroy,
  SimpleChanges,
  ElementRef,
  ViewChild,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { A11yModule } from '@angular/cdk/a11y';
import { TranslatePipe } from '@core/pipes/translate.pipe';

export interface DrawerConfig {
  placement?: 'left' | 'right';
  size?: 'small' | 'medium' | 'large' | 'full';
  closable?: boolean;
  /** 'static': a click outside does not close the drawer */
  backdrop?: boolean | 'static';
  /** Close with the Escape key */
  keyboard?: boolean;
  animation?: boolean;
}

@Component({
  selector: 'app-base-drawer',
  standalone: true,
  imports: [CommonModule, A11yModule, TranslatePipe],
  templateUrl: './base-drawer.component.html',
  styleUrls: ['./base-drawer.component.scss'],
})
export class BaseDrawerComponent implements OnChanges, OnDestroy {
  @Input() isOpen = false;
  @Input() title = '';
  @Input() subtitle = '';
  @Input() icon = '';
  @Input() showHeader = true;
  @Input() showFooter = false;
  @Input() config: DrawerConfig = {
    placement: 'right',
    size: 'medium',
    closable: true,
    backdrop: true,
    keyboard: true,
    animation: true,
  };
  @Input() customClass = '';
  @Input() bodyClass = '';

  @Output() closeEvent = new EventEmitter<void>();

  @ViewChild('drawerElement') drawerElement?: ElementRef<HTMLElement>;

  @ViewChild('titleElement') titleElement?: ElementRef<HTMLElement>;

  titleId = `drawer-title-${Math.random().toString(36).slice(2, 11)}`;

  get drawerClass(): string {
    return [
      'drawer',
      this.config.placement || 'right',
      this.config.size || 'medium',
      this.config.animation ? 'slide' : '',
      this.customClass,
    ]
      .filter(Boolean)
      .join(' ');
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['isOpen']) this.lockPageScroll(this.isOpen);
    // The content changed: do not leave the focus on an element that is gone
    if (changes['title'] && this.isOpen) {
      setTimeout(() => this.titleElement?.nativeElement.focus());
    }
  }

  ngOnDestroy(): void {
    if (this.isOpen) this.lockPageScroll(false);
  }

  close(): void {
    this.isOpen = false;
    this.lockPageScroll(false);
    this.closeEvent.emit();
  }

  onBackdropClick(): void {
    if (this.config.backdrop === true) this.close();
  }

  onEscape(): void {
    // An open menu or select in the drawer closes first
    const openMenu = this.drawerElement?.nativeElement.querySelector(
      '[aria-expanded="true"]'
    );
    if (this.config.keyboard && !openMenu) this.close();
  }

  private lockPageScroll(locked: boolean): void {
    document.body.style.overflow = locked ? 'hidden' : '';
  }
}
