namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

public sealed class DesignacaoParaAutorizacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Designacao_ForaDaVigencia_NaoVale()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        (await cenario.TemDesignacaoAsync(Presidente, Inicio.AddDays(-2))).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(Presidente, Inicio.AddTicks(-10))).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(Presidente, Inicio)).Should().BeTrue();
        (await cenario.TemDesignacaoAsync(Presidente, Inicio.AddDays(10))).Should().BeFalse();
    }

    [Fact]
    public async Task Designacao_SemRegistro_NaoVale()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        PessoaDaBanca pessoa = new("emissor", "integrante");
        cenario.Contexto.Add(DesignacaoNaBanca.Criar(cenario.Banca.BancaId, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio));
        await cenario.Contexto.SaveChangesAsync();
        (await cenario.TemDesignacaoAsync(pessoa, Inicio)).Should().BeFalse();
    }

    [Fact]
    public async Task Designacao_AntesDoAto_NaoVale()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        PessoaDaBanca pessoa = new("emissor", "integrante");
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(cenario.Banca.BancaId, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);
        await cenario.IncluirNaPortariaAsync(pessoa, cenario.Banca.BancaId);
        designacao.Designar(cenario.PortariaId, cenario.VersaoId, Presidente, Inicio.AddDays(2));
        cenario.Contexto.Add(designacao);
        await cenario.Contexto.SaveChangesAsync();
        (await cenario.TemDesignacaoAsync(pessoa, Inicio.AddDays(1))).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(pessoa, Inicio.AddDays(2))).Should().BeTrue();
    }

    [Fact]
    public async Task Designacao_ProcessoOuFaseDiferente_NaoVale()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca outraFase = VinculosDaBanca.From(Guid.CreateVersion7(), cenario.Banca.BancaId).Value!;
        (await cenario.Consulta.TemDesignacaoVigenteAsync(Presidente.Emissor, Presidente.ContaId, Guid.CreateVersion7(), cenario.Banca, Inicio, default)).Should().BeFalse();
        (await cenario.Consulta.TemDesignacaoVigenteAsync(Presidente.Emissor, Presidente.ContaId, cenario.ProcessoId, outraFase, Inicio, default)).Should().BeFalse();
    }

    [Fact]
    public async Task Designacao_NaEtapa_ExigeAMesmaEtapa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca banca = await cenario.DesignarNaEtapaAsync();
        VinculosDaBanca outraEtapa = VinculosDaBanca.From(banca.FaseId, banca.BancaId, Guid.CreateVersion7()).Value!;
        (await cenario.Consulta.TemDesignacaoVigenteAsync(Presidente.Emissor, Presidente.ContaId, cenario.ProcessoId, banca, Inicio, default)).Should().BeTrue();
        (await cenario.Consulta.TemDesignacaoVigenteAsync(Presidente.Emissor, Presidente.ContaId, cenario.ProcessoId, outraEtapa, Inicio, default)).Should().BeFalse();
    }

    [Fact]
    public async Task Designacao_BancaRealDeOutroProcesso_NaoVale()
    {
        await using CenarioDeDesignacaoParaAutorizacao primeiro = await CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao segundo = await CriarAsync(fixture);
        (await segundo.TemDesignacaoAsync(Presidente, Inicio)).Should().BeTrue();
        (await primeiro.Consulta.TemDesignacaoVigenteAsync(Presidente.Emissor, Presidente.ContaId,
            primeiro.ProcessoId, segundo.Banca, Inicio, default)).Should().BeFalse();
    }

    [Fact]
    public async Task Revogacao_NoInstanteDaRevogacao_CortaNaChamadaSeguinte()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio.AddDays(2));
        DateTimeOffset instante = Inicio.AddDays(3);
        cenario.VicePresidencia.Revogar(Presidente, instante);
        await cenario.Contexto.SaveChangesAsync();
        (await cenario.TemDesignacaoAsync(Vice, instante)).Should().BeFalse();
        (await cenario.TemDesignacaoAsync(Vice, instante.AddTicks(-10))).Should().BeTrue();
    }
}
