namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;
using System.Text.Json.Nodes;

using Application.Commands.ProcessosSeletivos;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;

using Kernel.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Wolverine;

/// <summary>
/// Cobertura de concorrência: dois handlers
/// que carregam o MESMO processo via <c>ObterComConfiguracaoAsync</c> — um
/// <c>DefinirEtapas</c> e um <c>Publicar</c> — não podem produzir um estado
/// em que o processo está Publicado mas o snapshot congelado diverge da
/// configuração viva. O lock pessimista (<c>SELECT ... FOR UPDATE</c> em
/// <c>ProcessoSeletivoRepository.ObterComConfiguracaoAsync</c>) serializa os
/// dois handlers — a ordem de conclusão não é determinística, mas o
/// resultado final sempre é consistente numa das duas formas válidas.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class PublicacaoConcorrenciaTests
{
    private readonly CascadingFixture _fixture;

    public PublicacaoConcorrenciaTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "Definir etapas junto da publicação mantém o processo e o documento congelado coerentes")]
    public async Task DefinirEtapasConcorrenteComPublicar_NuncaDeixaEstadoInconsistente()
    {
        CascadingApiFactory api = _fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient cliente = api.CreateClient();
        (Guid processoId, Guid documentoId) = await SemearProcessoPublicavelAsync();

        (Result definicao, Result publicacao) = await DefinirEPublicarAsync(EtapasRevisadas(processoId), Publicacao(processoId, documentoId));

        await ConferirEtapasAsync(processoId, definicao, publicacao);
    }

    [Fact(DisplayName = "Definir preenchimento junto da publicação mantém o documento coerente")]
    public async Task DefinirPreenchimentoConcorrenteComPublicar_NuncaDeixaEstadoInconsistente()
    {
        await TiposDeAtoSeeder.SemearAsync(_fixture.Factory.Services);
        using HttpClient cliente = _fixture.Factory.CreateClient();
        (Guid processoId, Guid documentoId) = await SemearProcessoFederalAsync();
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas.PreenchimentoDeclarado declarado = PreenchimentoFederalDeTeste.Criar();
        DefinirPreenchimentoDasVagasCommand comando = new(processoId,
            new(RegraDeOcupacaoDasVagas.Lei12711.Codigo(), "v1"), declarado.Ordem,
            new(RegraDoQuadroDeRemanejamento.Lei12711.Codigo(), "v1"),
            [.. declarado.Linhas!.Reverse().Select(linha => new LinhaDoQuadroInput(linha!.ModalidadeCodigo, linha.Destinos))], new(RegraDoMomentoDoRemanejamento.NaHora.Codigo(), "v1"));
        (Result definicao, Result publicacao) = await DefinirEPublicarAsync(comando, Publicacao(processoId, documentoId));
        await ConferirPreenchimentoAsync(processoId, declarado, definicao, publicacao);
    }

    private async Task ConferirPreenchimentoAsync(Guid processoId,
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas.PreenchimentoDeclarado declarado, Result definicao, Result publicacao)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = await db.ProcessosSeletivos.AsNoTracking()
            .Include(p => p.Preenchimento!).ThenInclude(p => p.Linhas)
            .FirstAsync(p => p.Id == processoId);
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Publicado);
        if (definicao.IsFailure) definicao.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
        string[] esperado = definicao.IsSuccess
            ? [.. declarado.Linhas!.Reverse().Select(linha => linha!.ModalidadeCodigo!)]
            : [.. declarado.Linhas!.Select(linha => linha!.ModalidadeCodigo!)];
        processo.Preenchimento!.Linhas.Select(linha => linha.ModalidadeCodigo).Should().Equal(esperado);
        await ConferirPreenchimentoPublicadoAsync(db, processoId, esperado);
    }

    private static async Task ConferirPreenchimentoPublicadoAsync(UniPlusDbContext db, Guid processoId, string[] esperado)
    {
        JsonNode configuracao = await ConfiguracaoPublicadaAsync(db, processoId);
        configuracao["preenchimentoDasVagas"]!["quadroDeRemanejamento"]!.AsArray()
            .Select(linha => linha!["modalidadeCodigo"]!.GetValue<string>()).Should().Equal(esperado);
    }

    private static DefinirEtapasCommand EtapasRevisadas(Guid processoId) => new(
        processoId,
        [new EtapaProcessoInput(
            "Prova Discursiva (revisada)", CaraterEtapa.Classificatoria.Codigo(),
            TipoEtapaOrigemId: new Guid("019fee1e-7000-7000-8000-000000000001"),
            Peso: 1m, CondicaoDoPublico: [[new CondicaoPrecondicaoInput("MODALIDADE", "IGUAL", JsonSerializer.SerializeToElement("AC"))]], NotaMinima: null, Ordem: 1, Produtos: [], Bancas: [], Recursos: [],
            NotaMaxima: 10m, FormaDeAvaliacao: "OBJETIVA", FaseCodigo: "RESULTADO_FINAL")]);

    private static PublicarProcessoSeletivoCommand Publicacao(Guid processoId, Guid documentoId) =>
        new(processoId, Numero: null, PeriodoInscricaoInicio: null, PeriodoInscricaoFim: null,
            DocumentoEditalId: documentoId, Ato: DadosDoAtoDeTeste.Padrao);

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearProcessoPublicavelAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"Concorrência {Guid.CreateVersion7()}" });
        return (processo.Id, documento.Id);
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearProcessoFederalAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await SemearProcessoFederalSemCascataAsync(db, $"Concorrência Cascata {Guid.CreateVersion7()}");
    }

    private async Task<(Result Definicao, Result Publicacao)> DefinirEPublicarAsync<TDefinicao>(
        TDefinicao definicao, PublicarProcessoSeletivoCommand publicacao)
    {
        await using AsyncServiceScope definirEscopo = _fixture.Factory.Services.CreateAsyncScope();
        await using AsyncServiceScope publicarEscopo = _fixture.Factory.Services.CreateAsyncScope();
        IMessageBus definirBus = definirEscopo.ServiceProvider.GetRequiredService<IMessageBus>();
        IMessageBus publicarBus = publicarEscopo.ServiceProvider.GetRequiredService<IMessageBus>();
        Task<Result> definir = definirBus.InvokeAsync<Result>(definicao!);
        Task<Result> publicar = publicarBus.InvokeAsync<Result>(publicacao);
        await Task.WhenAll(definir, publicar);
        return (await definir, await publicar);
    }

    private async Task ConferirEtapasAsync(Guid processoId, Result definicao, Result publicacao)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = await db.ProcessosSeletivos.AsNoTracking().Include(p => p.Etapas).FirstAsync(p => p.Id == processoId);
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Publicado);
        if (definicao.IsFailure)
        {
            definicao.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
            processo.Etapas.Should().ContainSingle(etapa => etapa.Nome == "Prova Objetiva");
            return;
        }
        await ConferirEtapasRevisadasAsync(db, processo);
    }

    private static async Task ConferirEtapasRevisadasAsync(UniPlusDbContext db, ProcessoSeletivo processo)
    {
        processo.Etapas.Should().ContainSingle(etapa => etapa.Nome == "Prova Discursiva (revisada)");
        JsonNode configuracao = await ConfiguracaoPublicadaAsync(db, processo.Id);
        JsonArray etapas = configuracao["etapas"]!.AsArray();
        etapas.Should().ContainSingle();
        etapas[0]!["nome"]!.GetValue<string>().Should().Be("Prova Discursiva (revisada)");
    }

    private static async Task<JsonNode> ConfiguracaoPublicadaAsync(UniPlusDbContext db, Guid processoId)
    {
        VersaoConfiguracao versao = await db.VersoesConfiguracao.AsNoTracking().SingleAsync(versao => versao.ProcessoSeletivoId == processoId);
        return JsonNode.Parse(versao.ConfiguracaoCongelada)!;
    }

    private static async Task<(Guid ProcessoId, Guid DocumentoId)> SemearProcessoFederalSemCascataAsync(
        UniPlusDbContext db, string nome)
    {
        ProcessoSeletivo processo = Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos
            .ProcessoSeletivoPublicacaoSeeder.NovoProcessoComOfertaFederalECascata(nome, comCascata: false);
        await PrepararConfiguracaoAsync(processo, db, nome);
        await db.ProcessosSeletivos.AddAsync(processo);
        await MotivosDaHomologacaoSemeados.EscolherAsync(db, processo);

        DocumentoAPublicar documento = CriarDocumentoConfirmado(processo.Id);
        await db.DocumentosAPublicar.AddAsync(documento);

        await db.SaveChangesAsync();
        processo.DequeueDomainEvents();

        return (processo.Id, documento.Id);
    }

    private static async Task PrepararConfiguracaoAsync(ProcessoSeletivo processo, UniPlusDbContext db, string nome)
    {
        PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(processo);
        await ProcessoSeletivoPublicavelSeeder.GarantirCalendarioVigenteDoRecursoAsync(db, new() { Nome = nome });
        processo.DefinirAlgoritmoContagemPrazo(db.RolDeRegras.Single(r => r.Codigo == ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo() && r.Versao == "v1").Referencia()).IsSuccess.Should().BeTrue();
        CorrigirRecurso(processo, db);
    }

    private static DocumentoAPublicar CriarDocumentoConfirmado(Guid processoId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoId, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, string.Concat(Enumerable.Repeat("ab01234567", 7))[..64], TimeProvider.System).IsSuccess.Should().BeTrue();
        return documento;
    }

    private static void CorrigirRecurso(ProcessoSeletivo processo, UniPlusDbContext db)
    {
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.Codigo == "RESULTADO_FINAL");
        ReferenciaRegra prazo = db.RolDeRegras.Single(r => r.Codigo == RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo() && r.Versao == "v1").Referencia();
        ReferenciaRegra procedimento = db.RolDeRegras.Single(r => r.Codigo == RegraDeProcedimentoDoRecurso.Recorrecao.Codigo() && r.Versao == "v1").Referencia();
        Guid preliminar = fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
        RegraRecursoFase recurso = Unifesspa.UniPlus.Testes.Compartilhado.HomologacaoDasInscricoesDeTeste.RegraDeRecurso(preliminar, prazo, procedimento, "RECURSO_RESULTADO");
        PublicacoesDaFase publicacoes = Unifesspa.UniPlus.Testes.Compartilhado.HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa([.. fase.Produtos], recurso);
        OrigemDoTipoDeFase origem = new(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas) { Nome = fase.TipoFaseNome };
        FaseCronograma atualizada = FaseCronograma.Criar(fase.Chave, origem, new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel), publicacoes, [.. fase.BancasRequeridas]).Value!;
        processo.DefinirCronogramaFases([.. processo.CronogramaFases.Where(f => f.Id != fase.Id), atualizada], [], new([])).IsSuccess.Should().BeTrue();
    }

}
