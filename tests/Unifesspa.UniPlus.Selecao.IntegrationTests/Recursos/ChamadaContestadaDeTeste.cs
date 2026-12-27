namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>
/// O resultado de uma chamada que a banca da etapa publicou com dois documentos não aceitos, e o recurso contra ele. Depois do
/// parecer, a pessoa muda a resposta sobre a nacionalidade, e o documento pedido ao estrangeiro deixa de constar do cadastro.
/// </summary>
internal sealed class ChamadaContestadaDeTeste : IAsyncDisposable
{
    internal const string TextoDoLaudo = "O laudo fictício não traz a assinatura.";
    internal const string TextoDoRegistro = "O registro fictício está ilegível.";

    private const string Ato = "RESULTADO_DA_PROVA";
    private const string Nacionalidade = "NACIONALIDADE";

    private readonly CascadingFixture _fixture;
    private readonly ArquivosDoCadastroDeTeste _cadastros;
    private string _rota = string.Empty;
    private string _leitor = string.Empty;

    private ChamadaContestadaDeTeste(
        CascadingFixture fixture, ArquivosDoCadastroDeTeste cadastros, (DocumentoExigido Laudo, DocumentoExigido Registro) exigidos) =>
        (_fixture, _cadastros, Laudo, Registro) = (fixture, cadastros, exigidos.Laudo, exigidos.Registro);

    internal DocumentoExigido Laudo { get; }

    internal DocumentoExigido Registro { get; }

    internal CadastroComArquivos Cadastro { get; private set; } = null!;

    internal MotivoDeDecisao Motivo { get; private set; } = null!;

    /// <summary>A conta de quem deu o parecer contestado.</summary>
    internal string ContaDeQuemAvaliou => _cadastros.Leitura.Pessoa.Conta;

    private CenarioDeDesignacaoParaAutorizacao Designacoes => _cadastros.Leitura.Cenario.Designacoes;

    private UniPlusDbContext Banco => Designacoes.Contexto;

    internal static async Task<ChamadaContestadaDeTeste> CriarAsync(CascadingFixture fixture)
    {
        (DocumentoExigido Laudo, DocumentoExigido Registro) exigidos = (null!, null!);
        ArquivosDoCadastroDeTeste cadastros = await ArquivosDoCadastroDeTeste.CriarComLaudoNaConvocacaoAsync(fixture, (processo, laudo) =>
        {
            exigidos = (laudo, ExigirDoEstrangeiro(processo, laudo));
            DeclararORecursoDaEtapa(processo);
        });
        ChamadaContestadaDeTeste cenario = new(fixture, cadastros, exigidos);
        await cenario.AvaliarAsync();
        await cenario.PublicarERecorrerAsync();
        return cenario;
    }

    /// <summary>A consulta do recurso por quem integra a banca de recurso.</summary>
    internal async Task<HttpResponseMessage> ConsultarAsync()
    {
        using HttpClient cliente = _fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Pedido(HttpMethod.Get, _rota, _leitor);
        return await cliente.SendAsync(pedido);
    }

    public ValueTask DisposeAsync() => _cadastros.DisposeAsync();

    private async Task AvaliarAsync()
    {
        DesignacaoNaBanca avaliador = await _cadastros.Leitura.HabilitarAsync();
        Cadastro = await _cadastros.NovoAsync(avaliador, SituacaoDoArquivoDoCandidato.Verificado);
        await _cadastros.ResponderAsync(Cadastro, Nacionalidade, "ESTRANGEIRO");
        await _cadastros.AnexarAsync(Cadastro, Registro);
        Motivo = await OferecerMotivoAsync();
        await RegistrarParecerAsync([NaoAceito(Laudo, TextoDoLaudo), NaoAceito(Registro, TextoDoRegistro)]);
        await Banco.RespostasDaInscricao
            .Where(resposta => resposta.InscricaoId == Cadastro.InscricaoId && resposta.DadoCodigo == Nacionalidade)
            .ExecuteUpdateAsync(mudanca => mudanca.SetProperty(resposta => resposta.ValorCodigo, "NATO"));
    }

    private object NaoAceito(DocumentoExigido exigencia, string texto) => new
    {
        itemId = ItemDaAnalise.IdentificadorDe(Cadastro.CadastroId, exigencia.Id, null),
        resultado = "NAO_ACEITO",
        motivoId = Motivo.Id,
        texto,
    };

    private async Task<MotivoDeDecisao> OferecerMotivoAsync()
    {
        MotivoDeDecisao motivo = MotivoFicticioDeTeste.Novo(TipoMotivoDeDecisao.NotaDaEtapa, SentidoDoMotivo.Desfavoravel);
        Banco.Add(motivo);
        await Banco.SaveChangesAsync();
        await Banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {Designacoes.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {_cadastros.Leitura.Cenario.Banca.EtapaId!.Value}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}
            """);
        return motivo;
    }

    private async Task RegistrarParecerAsync(object[] itens)
    {
        string cadastro = LeituraPelaRotaDeTeste.Cadastro(Cadastro.CadastroId);
        using HttpResponseMessage consulta = await _cadastros.Leitura.ObterAsync(cadastro);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK, await consulta.Content.ReadAsStringAsync());
        using HttpClient cliente = _fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Pedido(HttpMethod.Post, _cadastros.Leitura.Rota($"{cadastro}/pareceres"), ContaDeQuemAvaliou);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Headers.TryAddWithoutValidation("If-Match", consulta.Headers.ETag!.Tag);
        pedido.Content = JsonContent.Create(new { itens, marcacoes = Array.Empty<JsonElement>() });
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static HttpRequestMessage Pedido(HttpMethod metodo, string rota, string conta)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return pedido;
    }

    private async Task PublicarERecorrerAsync()
    {
        VinculosDaBanca banca = await Designacoes.BancaDeRecursoAsync();
        (JulgamentoDeRecurso julgamento, Guid ato) = await JulgamentoComRecursoNoBanco.GravarDaInscricaoAsync(
            _fixture.Factory.Services, Designacoes, Cadastro.InscricaoId, await ResultadoContestadoAsync(), banca.BancaId);
        Guid parecer = await Banco.PareceresDaBanca.AsNoTracking()
            .Where(item => item.AvaliacaoId == Cadastro.CadastroId).Select(static item => item.Id).SingleAsync();
        Banco.Add(ResultadoDaAvaliacao.DoParecerVigente(ato, Cadastro.CadastroId, parecer));
        await Banco.SaveChangesAsync();
        _leitor = await IncluirNaBancaDeRecursoAsync(banca);
        _rota = $"/api/selecao/processos-seletivos/{Designacoes.ProcessoId}/fases/{banca.FaseId}/bancas/{banca.BancaId}"
            + $"/julgamentos-de-recurso/{julgamento.Id}/conteudo";
    }

    private async Task<(DecisaoContestada, IdentidadeDoItemDoEdital)> ResultadoContestadoAsync()
    {
        ConfiguracaoPublicada edital = await JulgamentoComRecursoNoBanco.EditalDaVersaoAsync(Designacoes);
        Guid chamada = await Banco.EncaminhamentosDaConvocacao.AsNoTracking()
            .Where(item => item.InscricaoId == Cadastro.InscricaoId).Select(static item => item.ChamadaId).SingleAsync();
        EtapaProcesso etapa = edital.Avaliacao.Etapas.Single();
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital
            .Dos(edital.Cronograma.CronogramaFases, edital.Avaliacao.Etapas)[etapa.Recursos.Single().ProdutoAncoraId];
        return (DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(etapa.Id), TipoMotivoDeDecisao.NotaDaEtapa, alvo: null, chamada), item);
    }

    private async Task<string> IncluirNaBancaDeRecursoAsync(VinculosDaBanca banca)
    {
        string conta = $"recurso.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            _fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId, CenarioDaVotacaoPelaApi.PermissaoDeJulgar);
        await Designacoes.DesignarAsync(banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
        return conta;
    }

    private static DocumentoExigido ExigirDoEstrangeiro(ProcessoSeletivo processo, DocumentoExigido laudo)
    {
        CondicaoGatilho estrangeiro = CondicaoGatilho.Criar(0, Nacionalidade, Operador.Igual, JsonSerializer.SerializeToElement("ESTRANGEIRO")).Value!;
        DocumentoExigido registro = DocumentoExigidoDeTeste.Novo().NaFase(processo.CronogramaFases.Single().Id)
            .NaEtapa(processo.Etapas.Single().Id).NoFormulario(PapelDoFormularioDeTeste.Habilitacao).Condicional([estrangeiro])
            .ComTipo("REGISTRO_MIGRATORIO", "Registro migratório", "IDENTIFICACAO").ComBasesLegais([DocumentoExigidoBaseLegal.Criar(
                "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!]).Criar().Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos(
            [RegraDeComprovacao.CriarRegraDeDocumento(laudo, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(registro, 1).Value!])
            .IsSuccess.Should().BeTrue();
        return registro;
    }

    // A etapa publica o preliminar, que abre o recurso, e o definitivo, que a publicação do edital exige de quem publica o preliminar.
    private static void DeclararORecursoDaEtapa(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        ProdutoDaEtapa preliminar = ProdutoDaEtapa.Criar(Ato, PapelDaPublicacaoPrevista.Preliminar);
        etapa.DefinirTiposDeDecisao([TipoMotivoDeDecisao.NotaDaEtapa.Codigo()]).IsSuccess.Should().BeTrue();
        etapa.DefinirProdutos([preliminar, ProdutoDaEtapa.Criar(Ato, PapelDaPublicacaoPrevista.Definitivo)]).IsSuccess.Should().BeTrue();
        etapa.DefinirRecursos([RecursoComConferencia(processo, preliminar.Id)]).IsSuccess.Should().BeTrue();
    }

    private static RecursoDaEtapa RecursoComConferencia(ProcessoSeletivo processo, Guid preliminarId) => RecursoDaEtapa.Criar(
        Regra(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo()),
        ParametrosDoRecursoDeTeste.DeclaradosDe(processo.CronogramaFases.Single().RegraRecurso!.Parametros),
        preliminarId,
        ProcedimentosDeRecurso.De([ProcedimentoDeRecursoDeclarado.De(
            TipoMotivoDeDecisao.NotaDaEtapa, null, Regra(RegraDeProcedimentoDoRecurso.Conferencia.Codigo()))])).Value!;

    private static ReferenciaRegra Regra(string codigo) => ReferenciaRegra.De(codigo, "v1", new string('d', 64));
}
