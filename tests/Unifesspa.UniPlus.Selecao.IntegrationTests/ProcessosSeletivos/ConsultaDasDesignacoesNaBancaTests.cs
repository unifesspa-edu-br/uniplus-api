namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

public sealed class ConsultaDasDesignacoesNaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Suplente = new("emissor", "suplente");
    private static readonly PessoaDaBanca Integrante = new("emissor", "integrante");

    [Fact]
    public async Task TemDesignacaoVigente_TitularVigente_RetornaVerdadeiro()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        (await cenario.TemDesignacaoAsync(Presidente, Inicio)).Should().BeTrue();
    }

    [Fact]
    public async Task TemDesignacaoVigente_SuplenteSemSubstituicao_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        (await cenario.TemDesignacaoAsync(Suplente, Inicio.AddDays(3))).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_SuplenteComSubstituicaoEmCurso_RetornaVerdadeiro()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(cenario.Presidencia, suplente);
        (await cenario.TemDesignacaoAsync(Suplente, Inicio.AddDays(2))).Should().BeTrue();
    }

    [Fact]
    public async Task TemDesignacaoVigente_SubstituicaoAindaNaoIniciada_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(cenario.Presidencia, suplente);
        (await cenario.TemDesignacaoAsync(Suplente, Inicio.AddDays(2).AddTicks(-10))).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_SubstituicaoEncerradaAntecipadamente_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        SubstituicaoNaBanca substituicao = await cenario.SubstituirAsync(cenario.Presidencia, suplente);
        substituicao.AnteciparFim(Inicio.AddDays(3)).IsSuccess.Should().BeTrue();
        await cenario.Contexto.SaveChangesAsync();
        (await cenario.TemDesignacaoAsync(Suplente, Inicio.AddDays(3))).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_DesignacaoRevogada_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        cenario.Presidencia.Revogar(Presidente, Inicio.AddDays(1));
        await cenario.Contexto.SaveChangesAsync();
        (await cenario.TemDesignacaoAsync(Presidente, Inicio.AddDays(1))).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_DesignacaoDeOutraBanca_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca outra = await cenario.BancaDaEtapaAsync();
        (await cenario.TemDesignacaoNaBancaAsync(outra, Presidente, Inicio)).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_DesignacaoDeOutroProcesso_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao primeiro = await CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao segundo = await CriarAsync(fixture);
        (await primeiro.Consulta.TemDesignacaoVigenteAsync(Presidente.Emissor, Presidente.ContaId,
            primeiro.ProcessoId, segundo.Banca, Inicio, default)).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_BancaForaDaFasePedida_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca lugar = VinculosDaBanca.From(Guid.CreateVersion7(), cenario.Banca.BancaId).Value!;
        (await cenario.TemDesignacaoNaBancaAsync(lugar, Presidente, Inicio)).Should().BeFalse();
    }

    [Fact]
    public async Task ExercePresidencia_PresidenciaSemSubstituicao_RetornaVerdadeiro()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        (await ExercePresidenciaAsync(cenario, Presidente, Inicio.AddDays(3))).Should().BeTrue();
    }

    [Fact]
    public async Task ExercePresidencia_AntesDaSubstituicao_APresidenciaExerceEViceNao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        DateTimeOffset antes = Inicio.AddDays(2).AddTicks(-10);

        (await ExercePresidenciaAsync(cenario, Presidente, antes)).Should().BeTrue();
        (await ExercePresidenciaAsync(cenario, Vice, antes)).Should().BeFalse();
    }

    [Fact]
    public async Task ExercePresidencia_PresidenciaSubstituidaEmCurso_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        (await ExercePresidenciaAsync(cenario, Presidente, Inicio.AddDays(3))).Should().BeFalse();
    }

    [Fact]
    public async Task ExercePresidencia_ViceSubstituindoPresidenciaEmCurso_RetornaVerdadeiro()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        (await ExercePresidenciaAsync(cenario, Vice, Inicio.AddDays(2))).Should().BeTrue();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task ExercePresidencia_ViceForaDoPeriodoDaSubstituicao_RetornaFalso(int dia)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        (await ExercePresidenciaAsync(cenario, Vice, Inicio.AddDays(dia))).Should().BeFalse();
    }

    [Fact]
    public async Task ExercePresidencia_ViceSubstituindoIntegrante_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        DesignacaoNaBanca integrante = await cenario.DesignarAsync(cenario.Banca, Integrante, FuncaoNaBanca.Integrante);
        await cenario.SubstituirAsync(integrante, cenario.VicePresidencia);
        (await ExercePresidenciaAsync(cenario, Vice, Inicio.AddDays(3))).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_PresidenteSubstituidoEmCurso_RetornaFalso()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        (await cenario.TemDesignacaoAsync(Presidente, Inicio.AddDays(3))).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(Vice, Inicio.AddDays(3))).Should().BeTrue();
    }

    [Fact]
    public async Task TemDesignacaoVigente_IntegranteTitularSubstituidoPorSuplente_SaiOTitularEEntraOSuplente()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await IntegranteSubstituidoPorSuplenteAsync(cenario);
        (await cenario.TemDesignacaoAsync(Integrante, Inicio.AddDays(3))).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(Suplente, Inicio.AddDays(3))).Should().BeTrue();
    }

    [Fact]
    public async Task TemDesignacaoVigente_SubstituicaoAindaNaoIniciada_TitularSubstituidoSegueAtuando()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await IntegranteSubstituidoPorSuplenteAsync(cenario);
        DateTimeOffset antesDoInicio = Inicio.AddDays(2).AddTicks(-10);
        (await cenario.TemDesignacaoAsync(Integrante, antesDoInicio)).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Presidente, antesDoInicio)).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Suplente, antesDoInicio)).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_SubstituicaoEncerradaAntecipadamente_TitularVoltaNoInstanteDoFim()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        SubstituicaoNaBanca substituicao = await IntegranteSubstituidoPorSuplenteAsync(cenario);
        substituicao.AnteciparFim(Inicio.AddDays(3)).IsSuccess.Should().BeTrue();
        await cenario.Contexto.SaveChangesAsync();
        (await cenario.TemDesignacaoAsync(Integrante, Inicio.AddDays(3).AddTicks(-10))).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(Integrante, Inicio.AddDays(3))).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Suplente, Inicio.AddDays(3))).Should().BeFalse();
    }

    [Fact]
    public async Task TemDesignacaoVigente_NoInstanteExatoDoFimDaSubstituicao_TitularVoltaESuplenteSai()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await IntegranteSubstituidoPorSuplenteAsync(cenario);
        DateTimeOffset fim = Inicio.AddDays(4);
        (await cenario.TemDesignacaoAsync(Integrante, fim.AddTicks(-10))).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(Suplente, fim.AddTicks(-10))).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Integrante, fim)).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Suplente, fim)).Should().BeFalse();
    }

    [Fact]
    public async Task ExercePresidencia_PresidenciaVoltaAoTitularNoInstanteExatoDoFimDaSubstituicao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        DateTimeOffset fim = Inicio.AddDays(4);
        (await ExercePresidenciaAsync(cenario, Presidente, fim.AddTicks(-10))).Should().BeFalse();
        (await ExercePresidenciaAsync(cenario, Presidente, fim)).Should().BeTrue();
        (await ExercePresidenciaAsync(cenario, Vice, fim)).Should().BeFalse();
    }

    [Fact]
    public async Task ExercePresidencia_AposAnteciparFim_PresidenciaVoltaEViceDeixaDeExercer()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        SubstituicaoNaBanca substituicao = await cenario.SubstituirAsync(cenario.Presidencia, cenario.VicePresidencia);
        DateTimeOffset fim = Inicio.AddDays(3);
        substituicao.AnteciparFim(fim).IsSuccess.Should().BeTrue();
        await cenario.Contexto.SaveChangesAsync();

        (await ExercePresidenciaAsync(cenario, Presidente, fim.AddTicks(-10))).Should().BeFalse();
        (await ExercePresidenciaAsync(cenario, Vice, fim.AddTicks(-10))).Should().BeTrue();
        (await ExercePresidenciaAsync(cenario, Presidente, fim)).Should().BeTrue();
        (await ExercePresidenciaAsync(cenario, Vice, fim)).Should().BeFalse();
    }

    private static async Task<SubstituicaoNaBanca> IntegranteSubstituidoPorSuplenteAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        DesignacaoNaBanca integrante = await cenario.DesignarAsync(cenario.Banca, Integrante, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(cenario.Banca, Suplente, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        return await cenario.SubstituirAsync(integrante, suplente);
    }

    private static Task<bool> ExercePresidenciaAsync(CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, DateTimeOffset instante) =>
        cenario.Consulta.ExercePresidenciaAsync(pessoa.Emissor, pessoa.ContaId, cenario.ProcessoId, cenario.Banca, instante, default);
}
