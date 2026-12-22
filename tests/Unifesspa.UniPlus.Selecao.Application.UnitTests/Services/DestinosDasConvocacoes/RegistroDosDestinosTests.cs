namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DestinosDasConvocacoes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Registro;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class RegistroDosDestinosTests
{
    [Fact(DisplayName = "Outro módulo recebe o cálculo dos destinos pela porta, no escopo da requisição")]
    public void AddSelecaoApplication_ResolveAPortaDosDestinos()
    {
        ServiceCollection servicos = new();
        servicos.AddSelecaoApplication();
        servicos.AddScoped(static _ => Substitute.For<IProcessoSeletivoRepository>());
        servicos.AddScoped(static _ => Substitute.For<IInscricaoRepository>());
        servicos.AddScoped(static _ => Substitute.For<IRegistroCodecsEnvelope>());
        servicos.AddScoped(static _ => Substitute.For<ILeitorDasRespostasDoEnquadramento>());
        servicos.AddScoped(static _ => Substitute.For<IResolvedorFusoInstitucional>());

        using ServiceProvider provedor = servicos.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using IServiceScope escopo = provedor.CreateScope();

        escopo.ServiceProvider.GetRequiredService<IDestinosDasConvocacoes>().Should().BeOfType<DestinosDasConvocacoesNaVersao>();
    }
}
