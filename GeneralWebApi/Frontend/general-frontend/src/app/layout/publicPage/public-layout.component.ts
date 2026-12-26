// Path: GeneralWebApi/Frontend/general-frontend/src/app/layout/publicPage/public-layout.component.ts
import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

/**
 * Pages without sidebar and header: sign in, password reset, errors.
 * Its styles are in styles/components/_layout.scss
 */
@Component({
  standalone: true,
  selector: 'app-public-layout',
  templateUrl: './public-layout.component.html',
  imports: [RouterOutlet],
})
export class PublicLayoutComponent {}
