// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/system-monitor/components/messaging-health-card/messaging-health-card.component.ts
import { Component, Input, Output, EventEmitter } from '@angular/core';
import { CommonModule } from '@angular/common';
import { BaseBadgeComponent } from '../../../../Shared/components/base';
import { MessagingHealth } from '../../../../core/services/health-check.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';

@Component({
  selector: 'app-messaging-health-card',
  standalone: true,
  imports: [CommonModule, BaseBadgeComponent, TranslatePipe],
  templateUrl: './messaging-health-card.component.html',
  styleUrls: ['./messaging-health-card.component.scss'],
})
export class MessagingHealthCardComponent {
  @Input() messagingHealth: MessagingHealth | null = null;
  @Input() isLoading = false;
  @Output() refresh = new EventEmitter<void>();

  getStatusVariant(): 'success' | 'danger' | 'warning' {
    if (!this.messagingHealth) return 'warning';
    if (this.messagingHealth.status === 'Healthy') return 'success';
    if (this.messagingHealth.status === 'Disabled') return 'warning';
    return 'danger';
  }

  getConnectLatencyClass(): string {
    const ms = this.messagingHealth?.responseTimeMs;
    if (ms == null) return 'neutral';
    if (ms < 100) return 'excellent';
    if (ms < 300) return 'good';
    if (ms < 800) return 'warning';
    return 'poor';
  }

  onRefresh(): void {
    this.refresh.emit();
  }
}
