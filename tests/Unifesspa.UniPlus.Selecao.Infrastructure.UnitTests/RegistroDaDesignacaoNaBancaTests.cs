namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;
using Unifesspa.UniPlus.Selecao.Infrastructure;
using Unifesspa.UniPlus.Selecao.Infrastructure.Authorization;

public sealed class RegistroDaDesignacaoNaBancaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registro_ComSelecao_UsaConsultaDasDesignacoesNasDuasOrdens(bool selecaoPrimeiro)
    {
        ServiceCollection servicos = [];
        if (selecaoPrimeiro) { servicos.AddSelecaoInfrastructure(); }
        servicos.AddAutorizacao(new ConfigurationBuilder().Build());
        if (!selecaoPrimeiro) { servicos.AddSelecaoInfrastructure(); }
        ServiceDescriptor registro = servicos.Single(item => item.ServiceType == typeof(IDesignacaoDeBanca));
        registro.ImplementationType.Should().Be<ConsultaDasDesignacoesNaBanca>();
        registro.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public async Task Registro_SemSelecao_RecusaDesignacao()
    {
        ServiceCollection servicos = [];
        servicos.AddAutorizacao(new ConfigurationBuilder().Build());
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        IDesignacaoDeBanca designacoes = provedor.GetRequiredService<IDesignacaoDeBanca>();
        (await designacoes.ExisteDesignacaoVigenteAsync(Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, default)).Should().BeFalse();
        (await designacoes.ConduzOTrabalhoDaBancaAsync("emissor", "conta", Guid.CreateVersion7(), VinculosDaBanca.From(Guid.CreateVersion7(), Guid.CreateVersion7()).Value!,
            DateTimeOffset.UnixEpoch, default)).Should().BeFalse();
        (await designacoes.IntegraABancaAsync("emissor", "conta", Guid.CreateVersion7(), VinculosDaBanca.From(Guid.CreateVersion7(), Guid.CreateVersion7()).Value!,
            DateTimeOffset.UnixEpoch, default)).Should().BeFalse();
    }
}
