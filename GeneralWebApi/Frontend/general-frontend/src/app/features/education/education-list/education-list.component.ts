// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/education/education-list/education-list.component.ts
import { Component } from '@angular/core';
import { DocumentListComponent } from '../../employee-documents/document-list/document-list.component';
import { EDUCATION } from '../../employee-documents/document-kinds';

@Component({
  selector: 'app-education-list',
  standalone: true,
  imports: [DocumentListComponent],
  template: `<app-document-list [kind]="kind"></app-document-list>`,
})
export class EducationListComponent {
  readonly kind = EDUCATION;
}
