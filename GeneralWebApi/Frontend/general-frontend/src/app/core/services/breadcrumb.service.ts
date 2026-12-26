// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/breadcrumb.service.ts
import { Injectable, signal } from '@angular/core';

/**
 * Lets a detail page show a name in the breadcrumb instead of an id
 */
@Injectable({ providedIn: 'root' })
export class BreadcrumbService {
  /** Set by the page when its data is loaded, empty again when it is left */
  pageName = signal('');
}
