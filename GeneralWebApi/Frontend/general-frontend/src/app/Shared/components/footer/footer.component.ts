// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/footer/footer.component.ts
import { Component, Input, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { RuntimeConfigService } from '@core/config/runtime-config.service';

@Component({
  standalone: true,
  selector: 'app-footer',
  templateUrl: './footer.component.html',
  styleUrls: ['./footer.component.scss'],
  imports: [CommonModule, TranslatePipe],
})
export class FooterComponent {
  @Input() showVersion = true;
  @Input() version = '1.0.0';
  readonly appName = inject(RuntimeConfigService).config.appName;
  @Input() year = new Date().getFullYear();
  @Input() isPublicLayout = false;
}
