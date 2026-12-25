// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/base/base-avatar/base-avatar.component.ts
import {
  Component,
  Input,
  OnChanges,
  OnDestroy,
  SimpleChanges,
  inject,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { Subscription } from 'rxjs';
import { DocumentService } from '@core/services/document.service';

export type AvatarSize = 'small' | 'medium' | 'large' | 'xlarge';
export type AvatarShape = 'circle' | 'square' | 'rounded';
export type AvatarStatus = 'online' | 'offline' | 'away' | 'busy';

@Component({
  selector: 'app-base-avatar',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './base-avatar.component.html',
  styleUrls: ['./base-avatar.component.scss'],
})
export class BaseAvatarComponent implements OnChanges, OnDestroy {
  private documentService = inject(DocumentService);
  private download?: Subscription;
  private objectUrl = '';

  @Input() src = '';
  @Input() alt = '';
  @Input() fallbackText = '';
  @Input() icon = '';
  @Input() size: AvatarSize = 'medium';
  @Input() shape: AvatarShape = 'circle';
  @Input() showBadge = false;
  @Input() badgeCount: number | null = null;
  @Input() badgeSize: 'small' | 'medium' | 'large' = 'medium';
  @Input() status: AvatarStatus | null = null;
  @Input() customClass = '';

  error = false;
  imageSrc = '';

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['src']) {
      this.loadImage();
    }
  }

  ngOnDestroy(): void {
    this.releaseImage();
  }

  /**
   * Uploaded files need the access token, so they are fetched as a blob.
   * Only the file ID is taken from src: the token must never go to a host found in user data.
   */
  private loadImage(): void {
    this.releaseImage();
    this.error = false;

    const fileId = /\/document\/files\/download\/(\d+)$/.exec(
      this.src ?? ''
    )?.[1];
    if (!fileId) {
      this.imageSrc = this.src;
      return;
    }

    this.download = this.documentService
      .downloadFile(Number(fileId))
      .subscribe({
        next: blob => {
          this.objectUrl = URL.createObjectURL(blob);
          this.imageSrc = this.objectUrl;
        },
        error: () => this.onImageError(),
      });
  }

  private releaseImage(): void {
    this.download?.unsubscribe();
    if (this.objectUrl) {
      URL.revokeObjectURL(this.objectUrl);
      this.objectUrl = '';
    }
    this.imageSrc = '';
  }

  get avatarClass(): string {
    const classes = [
      'base-avatar',
      this.size !== 'medium' ? this.size : '',
      this.shape !== 'circle' ? this.shape : '',
      this.customClass,
    ].filter(Boolean);

    return classes.join(' ');
  }

  get badgeClass(): string {
    const classes = ['avatar-badge'];
    if (this.badgeSize !== 'medium') {
      classes.push(`${this.badgeSize}-badge`);
    }
    return classes.join(' ');
  }

  onImageError(): void {
    this.error = true;
  }
}
