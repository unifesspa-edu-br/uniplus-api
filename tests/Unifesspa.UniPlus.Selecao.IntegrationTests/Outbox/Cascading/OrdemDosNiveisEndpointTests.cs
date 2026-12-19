namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static PassosDoEnvelopeFechado;

[Collection(CascadingCollection.Name)]
public sealed class OrdemDosNiveisEndpointTests(CascadingFixture ambienteDeTeste)
{
    [Fact]
    public async Task DefinirNiveis_ConsultaEEnvelope_MantemMesmaOrdem()
    {
        Cenario cenario = await PrepararAsync(ambienteDeTeste.Factory);
        await ConfigurarTodasAsDimensoesAsync(cenario);
        string[] rotulos = await DefinirEscalaAsync(cenario);
        EtapaProcessoDto consultada = (await cenario.Ctx.ObterProcessoAsync()).Etapas.Single(e => e.Id == cenario.RedacaoId);
        await CompletarResultadoAsync(cenario);
        await PublicarV1Async(cenario);
        string[] congelados = await LerNiveisCongeladosAsync(cenario);
        rotulos.Should().Equal("Não atende", "Completo", "Parcial");
        consultada.Avaliacao.EscalaDeAtendimento!.Select(n => n.Rotulo).Should().Equal(rotulos);
        consultada.Avaliacao.EscalaDeAtendimento!.Select(n => n.Chave).Should().Equal("nivel_nao_atende", "nivel_completo", "nivel_parcial");
        consultada.Avaliacao.ItensDeAvaliacao.Single().Chave.Should().Be("item");
        congelados.Should().Equal(rotulos);
    }

    private static async Task CompletarResultadoAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = cenario.Api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await ProcessoSeletivoPublicavelSeeder.GarantirCalendarioVigenteDoRecursoAsync(db, new() { Nome = "Processo de teste" });
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterComConfiguracaoAsync(cenario.Ctx.ProcessoId))!;
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.Codigo == "RESULTADO_FINAL");
        FaseCronograma atualizada = CriarFaseComRecurso(fase, db);
        processo.DefinirCronogramaFases([.. processo.CronogramaFases.Where(f => f.Id != fase.Id), atualizada], [], new([ConferenciaDoRecurso(processo, fase, atualizada)])).IsSuccess.Should().BeTrue();
        FormularioDoRecursoDeTeste.Definir(processo, fase.Id);
        processo.DefinirAlgoritmoContagemPrazo(db.RolDeRegras.Single(r => r.Codigo == ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo() && r.Versao == "v1").Referencia()).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    }

    private static ConferenciaDaBancaDeclarada ConferenciaDoRecurso(ProcessoSeletivo processo, FaseCronograma fase, FaseCronograma atualizada)
    {
        IdentidadeDaBanca existente = processo.IdentidadesDasBancas.Single(b => b.Chave == fase.BancasRequeridas.Single(r => r.Tipo.Codigo == TipoDeBanca.HomologacaoDasInscricoes).Chave);
        BancaRequerida recursos = atualizada.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos);
        return new(recursos.Chave, [.. existente.ModalidadesDaConvocacao.Select(m => ModalidadeDaConvocacaoCopiada.Criar(m.Codigo, m.OrigemId))], []);
    }

    private static FaseCronograma CriarFaseComRecurso(FaseCronograma fase, UniPlusDbContext db)
    {
        ReferenciaRegra prazo = db.RolDeRegras.Single(r => r.Codigo == RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo() && r.Versao == "v1").Referencia();
        ReferenciaRegra revisao = db.RolDeRegras.Single(r => r.Codigo == RegraDeProcedimentoDoRecurso.Recorrecao.Codigo() && r.Versao == "v1").Referencia();
        ReferenciaRegra conferencia = db.RolDeRegras.Single(r => r.Codigo == RegraDeProcedimentoDoRecurso.Conferencia.Codigo() && r.Versao == "v1").Referencia();
        Guid preliminar = fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
        RegraRecursoFase recurso = RegraRecursoFase.Criar(prazo, ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = "RECURSO_RESULTADO" }, preliminar,
            ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.HomologacaoDasInscricoes, null, revisao), ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.AnaliseDocumental, null, conferencia)])).Value!;
        PublicacoesDaFase publicacoes = new([.. fase.Produtos], recurso, ["HOMOLOGACAO_DAS_INSCRICOES", "ANALISE_DOCUMENTAL"], fase.RegraDeHomologacao);
        OrigemDoTipoDeFase origem = new(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas) { Nome = fase.TipoFaseNome };
        return FaseCronograma.Criar(fase.Chave, origem, new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel), publicacoes, [.. fase.BancasRequeridas, BancasDeTeste.DeRecursosDaFase()]).Value!;
    }

    private static async Task<string[]> DefinirEscalaAsync(Cenario cenario)
    {
        JsonArray etapas = EtapasComEscala(cenario);
        using HttpResponseMessage resposta = await cenario.Ctx.PutEtapasAsync([.. etapas.Select(e => (object)e!)]);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        EtapaProcessoDto etapa = (await cenario.Ctx.ObterProcessoAsync()).Etapas.Single(e => e.Id == cenario.RedacaoId);
        return [.. etapa.Avaliacao.EscalaDeAtendimento!.Select(n => n.Rotulo)];
    }

    private static JsonArray EtapasComEscala(Cenario cenario)
    {
        JsonArray etapas = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.EtapasIniciais(cenario.Ctx.Catalogos.TipoBancaId))!.AsArray();
        etapas[0]!["id"] = cenario.ObjetivaId;
        etapas[1]!["id"] = cenario.RedacaoId;
        etapas[2]!["id"] = cenario.EntrevistaId;
        etapas[1]!["passoDoLancamento"] = null;
        etapas[1]!["itensDeAvaliacao"] = JsonSerializer.SerializeToNode(new[] { new { rotulo = "Item", pontuacaoMaxima = 100m } });
        etapas[1]!["escalaDeAtendimento"] = NiveisDeclarados();
        return etapas;
    }

    private static JsonNode? NiveisDeclarados() => JsonSerializer.SerializeToNode(new[]
    {
        new { rotulo = "Não atende", fracao = 0m },
        new { rotulo = "Completo", fracao = 1m },
        new { rotulo = "Parcial", fracao = 0.5m },
    });

    private static async Task<string[]> LerNiveisCongeladosAsync(Cenario cenario)
    {
        await using AsyncServiceScope escopo = cenario.Api.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await contexto.Set<VersaoConfiguracao>().SingleAsync(v => v.ProcessoSeletivoId == cenario.Ctx.ProcessoId);
        JsonNode envelope = JsonNode.Parse(versao.ConfiguracaoCongelada)!;
        JsonNode etapa = envelope["etapas"]!.AsArray().Single(e => e!["nome"]!.GetValue<string>() == "Redação")!;
        ConferirChavesCongeladas(etapa);
        return [.. etapa["escalaDeAtendimento"]!.AsArray().Select(n => n!["rotulo"]!.GetValue<string>())];
    }
    private static void ConferirChavesCongeladas(JsonNode etapa)
    {
        etapa["itensDeAvaliacao"]![0]!["chave"]!.GetValue<string>().Should().Be("item");
        etapa["escalaDeAtendimento"]!.AsArray().Select(n => n!["chave"]!.GetValue<string>())
            .Should().Equal("nivel_nao_atende", "nivel_completo", "nivel_parcial");
    }
}
