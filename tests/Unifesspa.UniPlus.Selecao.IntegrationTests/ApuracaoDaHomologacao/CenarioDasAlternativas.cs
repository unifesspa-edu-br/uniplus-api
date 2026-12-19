namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class CenarioDasAlternativas
{
    public static async Task<CenarioDaConsultaComPostgres> CriarAsync(CascadingFixture fixture, bool comEnquadramento = false)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OpcoesDoProcessoSeletivoPublicavel opcoes = await OpcoesAsync(banco, comEnquadramento);
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco, opcoes);
        await CenarioDaRegraVazia.PublicarAsync(fixture, processo.Id, documento.Id);
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.AsNoTracking().SingleAsync(v => v.ProcessoSeletivoId == processo.Id);
        await AtoNoRegistroCentral.LerAsync(fixture.Factory, versao.AtoCriadorId);
        await CenarioDaRegraVazia.AguardarDivulgacaoAsync(fixture, processo.Id);
        return new(escopo, new(processo.Id, processo.Etapas.Single().Id, Guid.Empty, Guid.Empty), CenarioDaRegraVazia.Ato(escopo.ServiceProvider, versao));
    }

    private static async Task<OpcoesDoProcessoSeletivoPublicavel> OpcoesAsync(UniPlusDbContext banco, bool comEnquadramento)
    {
        OpcoesDoProcessoSeletivoPublicavel opcoes = await ProcessoDoEnemPublicadoDeTeste.ComNotaDoEnemAsync(banco,
            new() { Nome = $"Processo {Guid.NewGuid():N}", ComBancaDeImportacaoDasNotas = true, ImportacaoDoInepJaEncerrada = true, EdicaoDoExameDaRegraDeHomologacao = 2025 });
        Action<ProcessoSeletivo>? configurarEnem = opcoes.Complementar;
        return opcoes with { Complementar = processo => { configurarEnem!(processo); DefinirAlternativas(processo, comEnquadramento); } };
    }

    private static void DefinirAlternativas(ProcessoSeletivo processo, bool comEnquadramento)
    {
        FaseCronograma original = processo.CronogramaFases.Single(f => f.RegraDeHomologacao is not null);
        FaseCronograma alterada = CopiarComRegra(original, comEnquadramento);
        FaseCronograma[] fases = [.. processo.CronogramaFases.Select(f => f.Id == original.Id ? alterada : f)];
        Result resultado = processo.DefinirCronogramaFases(fases, [], new([]));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private static FaseCronograma CopiarComRegra(FaseCronograma fase, bool comEnquadramento)
    {
        OrigemDoTipoDeFase origem = new(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
            fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas)
        { Nome = fase.TipoFaseNome };
        DecisoesDeCronogramaDaFase cronograma = new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel)
        { NoMesmoMomentoDaAnterior = fase.NoMesmoMomentoDaAnterior, ReferenciaTemporalDosDados = fase.ReferenciaTemporalDosDados, EtapaDePreAnaliseChave = fase.EtapaDePreAnaliseChave };
        PublicacoesDaFase publicacoes = new([.. fase.Produtos], fase.RegraRecurso,
            [.. fase.TiposDeDecisao.Select(t => t.Codigo())], Regra(fase.RegraDeHomologacao!.ResultadoAtoCodigo, comEnquadramento));
        return FaseCronograma.Reidratar(fase.Chave, fase.Id, origem, cronograma, publicacoes, [.. fase.BancasRequeridas]);
    }

    private static RegraDeHomologacaoDasInscricoes Regra(string? resultado, bool comEnquadramento) => RegraDeHomologacaoDasInscricoes.Declarar(resultado,
        [HomologacaoDasInscricoesDeTeste.Alternativa(Condicao(comEnquadramento),
            HomologacaoDasInscricoesDeTeste.ConfirmacaoDoInep(edicaoDoExame: 2025)),
         HomologacaoDasInscricoesDeTeste.Alternativa(HomologacaoDasInscricoesDeTeste.ConfirmacaoDoInep(edicaoDoExame: 2025))]);
    private static CondicaoDeHomologacao Condicao(bool comEnquadramento)
    {
        PredicadoDnf? predicado = comEnquadramento ? PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(EdicoesDoEnem.Dado, Operador.Igual, JsonSerializer.SerializeToElement("2025")).Value!)]).Value! : null;
        return CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2026,
            HomologacaoDasInscricoesDeTeste.MotivoSemResultadoNoInep, predicado).Value!;
    }
}

