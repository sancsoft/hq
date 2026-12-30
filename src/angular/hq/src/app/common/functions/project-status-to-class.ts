import { ProjectColorStatus } from '../../enums/project-color-status';

export function projectStatusToClass(colorStatus: ProjectColorStatus): string {
  switch (colorStatus) {
    case ProjectColorStatus.Gray:
      return 'gray-450';

    case ProjectColorStatus.Green:
      return 'green-600';

    case ProjectColorStatus.Yellow:
      return 'yellow-550';

    case ProjectColorStatus.Red:
      return 'red-600';

    default:
      return 'gray-450';
  }
}
