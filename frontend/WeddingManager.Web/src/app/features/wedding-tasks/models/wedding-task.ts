/** Collaborator assigned to a wedding checklist task. */
export interface TaskAssignee {
  userId: string;
  name: string;
  hasProfileImage: boolean;
}

/** Checklist task returned by `/api/weddings/{weddingId}/tasks`. */
export interface WeddingTask {
  id: string;
  weddingId: string;
  title: string;
  description: string | null;
  dueDate: string | null;
  isCompleted: boolean;
  assignees: TaskAssignee[];
}

/** Payload for creating a new wedding task. */
export interface CreateWeddingTask {
  title: string;
  description: string | null;
  dueDate: string | null;
  assigneeUserIds?: string[];
}

/** Payload for updating a task's fields or completion status. */
export interface UpdateWeddingTask {
  title: string;
  description: string | null;
  dueDate: string | null;
  isCompleted: boolean;
  assigneeUserIds?: string[];
}
