using LangLab.Infrastructure.Docker;
using Pulumi;

return await Deployment.RunAsync(LocalDockerInfrastructure.Deploy);
