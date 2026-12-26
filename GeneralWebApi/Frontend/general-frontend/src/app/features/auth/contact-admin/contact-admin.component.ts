// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/auth/contact-admin/contact-admin.component.ts
import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { HeaderBrandComponent } from '../../../Shared/components/header/components/header-brand/header-brand.component';

@Component({
  selector: 'app-contact-admin',
  standalone: true,
  imports: [RouterLink, HeaderBrandComponent, TranslatePipe],
  templateUrl: './contact-admin.component.html',
  styleUrl: './contact-admin.component.scss',
})
export class ContactAdminComponent {}
