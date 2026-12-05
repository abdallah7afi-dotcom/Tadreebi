# Tadreebi | تدريبي

**An AI-powered platform designed to enhance the cooperative training experience for university students.**

## Overview

Tadreebi helps university students bridge the gap between academic knowledge and practical workplace experience through personalized tasks, weekly assessments, AI-powered feedback, and continuous skill development.

The platform was developed as a Minimum Viable Product (MVP) to provide students with a more structured, personalized, and effective cooperative training experience.

## Key Features

- **AI-Powered Task Recommendations** — Personalized tasks based on students' academic background, skills, training environment, and progress.
- **Weekly Assessments** — Track performance and identify areas for improvement.
- **Intelligent Task Evaluation** — Analyze submitted assignments and provide constructive feedback.
- **AI Training Assistant** — An intelligent assistant that supports students throughout their training journey.
- **Skill Development** — Monitor and improve academic and professional skills.
- **File Submission** — Support for PDF, Word, PowerPoint, Excel, images, and other file formats.
- **User Management** — User registration, authentication, and personalized profiles.

## Tech Stack

| Technology | Purpose |
|---|---|
| C# | Backend Development |
| ASP.NET Core | Web Framework |
| Razor Pages | Web Application Architecture |
| HTML & CSS | User Interface |
| Google Gemini API | Artificial Intelligence |
| JSON | MVP Data Storage |
| Microsoft Azure | Cloud Deployment Support |
| Git & GitHub | Version Control & Collaboration |

## Getting Started

### Prerequisites

- .NET 10 SDK
- Git
- Google Gemini API Key (optional)

### Installation

Clone the repository:

```bash
git clone https://github.com/abdallah7afi-dotcom/Tadreebi.git
cd Tadreebi
```

Restore dependencies:

```bash
dotnet restore
```

Run the application:

```bash
dotnet run
```

Open the local URL displayed in your terminal.

### AI Configuration

To enable AI-powered features, obtain an API key from [Google AI Studio](https://aistudio.google.com) and configure it using:

```bash
dotnet user-secrets set "Gemini:ApiKey" "YOUR_API_KEY"
```

Never commit API keys or sensitive credentials to the repository.

## Project Structure

```text
Tadreebi/
├── Models/        # Data models
├── Services/      # Business logic and AI integration
├── Pages/         # Application pages
├── wwwroot/       # Static assets and styles
├── Program.cs
└── README.md
```

## Future Improvements

- Database integration using Entity Framework Core.
- Supervisor dashboard and feedback system.
- Advanced performance and skill analytics.
- Enhanced security and scalability.
- Email verification and password recovery.

## Development Team

Developed collaboratively by:

- [Abdullah](https://github.com/abdallah7afi-dotcom)
- [Mutasim](https://github.com/IT-Mutasim)

## Project Status

**MVP — Under Development**

Tadreebi is an early-stage prototype focused on improving cooperative training through artificial intelligence and personalized learning.
