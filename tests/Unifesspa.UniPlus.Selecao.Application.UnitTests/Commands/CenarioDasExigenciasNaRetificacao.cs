namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

internal sealed class CenarioDasExigenciasNaRetificacao
{
    public const string ChaveDaPublicada = "publicada";
    private readonly CenarioDeRetificacaoPublicada _cenario;
    private readonly IEsquemaDoDocumentoDaConfiguracao _esquema;
    public JsonObject Documento { get; }
    public ProcessoSeletivo Processo => _cenario.Processo;
    public ServicosDoCongelamentoDeTeste Servicos => _cenario.Servicos;

    private CenarioDasExigenciasNaRetificacao(CenarioDeRetificacaoPublicada cenario, IEsquemaDoDocumentoDaConfiguracao esquema, JsonObject documento)
    {
        _cenario = cenario;
        _esquema = esquema;
        Documento = documento;
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO");
        Servicos.CadastrosDaRetificacao.TiposDeDocumento.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([tipo]);
    }

    public static CenarioDasExigenciasNaRetificacao Criar(int quantidade = 1, Action<ProcessoSeletivo>? preparar = null, ProcessoSeletivo? processoPreparado = null, string[]? chaves = null,
        Func<DocumentoExigidoDeTeste, DocumentoExigidoDeTeste>? ajustar = null)
    {
        ProcessoSeletivo processo = processoPreparado ?? NovoProcessoConforme();
        preparar?.Invoke(processo);
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        processo.DefinirAlgoritmoContagemPrazo(RegrasDoCatalogoDeTeste.AvancaDataUtil.Referencia()).IsSuccess.Should().BeTrue();
        RegraDeComprovacao[] regras = [.. Enumerable.Range(0, quantidade).Select(i => RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(processo, chaves?[i], ajustar), i).Value!)];
        processo.DefinirDocumentosExigidos(regras).IsSuccess.Should().BeTrue();
        SnapshotCanonico snapshot = new SnapshotPublicacaoCanonicalizer().Canonicalizar(new(processo, DadosDoEdital(), ProcessoSeletivoConformeBuilder.HashFixo,
            "America/Belem", null, null, DadosDoCatalogo(processo)));
        VersaoConfiguracao versao = Publicar(processo, snapshot.Bytes);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.Servicos.ComRegrasDeConsolidacao(RegrasDeConsolidacaoDeTeste.Catalogo());
        IEsquemaDoDocumentoDaConfiguracao esquema = new EsquemaDoDocumentoDaConfiguracao();
        return new(cenario, esquema, Projetar(processo, versao, esquema));
    }

    private static DocumentoExigido Exigencia(ProcessoSeletivo processo, string? chave, Func<DocumentoExigidoDeTeste, DocumentoExigidoDeTeste>? ajustar)
    {
        DocumentoExigidoDeTeste construtor = DocumentoExigidoDeTeste.Novo().NaFase(processo.CronogramaFases.OrderBy(static f => f.Ordem).First().Id)
        .ComTipoDeOrigem(CadastrosVivos.IdentidadeDe("LAUDO_MEDICO")).ComTipo("LAUDO_MEDICO", "Documento", "OUTROS")
        .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Norma institucional", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]);
        construtor = ajustar?.Invoke(construtor) ?? construtor;
        return (chave is null ? construtor.Criar() : construtor.Criar(chave)).Value!;
    }

    private static DadosDeCatalogoDaConfiguracaoPublicada DadosDoCatalogo(ProcessoSeletivo processo)
    {
        var valores = processo.DadosColetados.ToDictionary(static d => d.DadoCodigo,
            static d => d.TipoDeCampo.EhEscolha() ? (IReadOnlyList<ValorDominioDeclaradoCongelado>?)[new("TESTE", "Teste", 0)] : null, StringComparer.Ordinal);
        var atos = processo.CronogramaFases.SelectMany(static fase => fase.Produtos).Select(static p => p.AtoCodigo)
            .Distinct(StringComparer.Ordinal).ToDictionary(static codigo => codigo, static codigo => new TipoDeAtoCongelado(codigo, codigo, false, true, false), StringComparer.Ordinal);
        return new(ValoresSelecionaveisCongelados: valores, CalendarioDiasUteis: CalendarioPublicado(), TiposDeAtoCongelados: atos);
    }

    /// <summary>O calendário como a versão publicada o guarda, com o período que ele cobre.</summary>
    public static CalendarioDiasUteisCongelado CalendarioPublicado()
    {
        CalendarioDiasUteisCongelado calendario = ContagemDePrazosDeTeste.ComCalendarioVigente.CalendarioVigente!;
        return CalendarioDiasUteisCongelado.Criar(calendario.OrigemId, calendario.VersaoDoCalendario,
            CoberturaDoCalendarioCongelada.Criar(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).Value!, calendario.DiasNaoUteis).Value!;
    }

    private static JsonObject Projetar(ProcessoSeletivo processo, VersaoConfiguracao versao, IEsquemaDoDocumentoDaConfiguracao esquema)
    {
        ILogger<ProjecaoDaVersaoPublicada> logger = Substitute.For<ILogger<ProjecaoDaVersaoPublicada>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        Result<JsonObject> projetado = new ProjecaoDaVersaoPublicada(esquema, logger)
            .Projetar(new(processo.Id, versao.NumeroVersao, versao.VigenteAPartirDe, versao.ConfiguracaoCongelada));
        projetado.IsSuccess.Should().BeTrue(string.Join("; ", logger.ReceivedCalls().Where(c => c.GetArguments().Length > 2).Select(c => c.GetArguments()[2])));
        return projetado.Value!;
    }

    public void ConcluirFase()
    {
        FaseCronograma fase = Processo.CronogramaFases.Single();
        Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));
        AtoDoProcesso[] atos = [.. fase.Produtos.Select(produto => AtoPublicado(Processo.Id, fase, produto))];
        Servicos.Atos.ListarDoProcessoAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns(atos);
    }

    private static AtoDoProcesso AtoPublicado(Guid processoId, FaseCronograma fase, ProdutoDaFase produto) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(Guid.CreateVersion7(), processoId, produto.AtoCodigo, "Resultado", "1/2026", new DateOnly(2026, 1, 1),
            "Direção", "ceps", "processo", Guid.CreateVersion7(), [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaFase(fase, produto), 1)), Agora).Value!;

    public async Task<Result> RetificarAsync(JsonObject enviado, EditalDeclarado? edital = null)
    {
        (Result resposta, _) = await Servicos.RetificarAsync(Comando(enviado, edital), _esquema, Documento);
        return resposta;
    }

    public async Task<AnaliseDaRetificacaoDto> AnalisarAsync(JsonObject enviado, string? tipoDoAto = null)
    {
        Result<AnaliseDaRetificacaoDto> analise = await ResultadoDaAnaliseAsync(enviado, tipoDoAto);
        analise.IsSuccess.Should().BeTrue(analise.Error?.Message);
        return analise.Value!;
    }

    public async Task<Result<AnaliseDaRetificacaoDto>> ResultadoDaAnaliseAsync(JsonObject enviado, string? tipoDoAto = null)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success((JsonObject)Documento.DeepClone()));
        Servicos.Comparacao = new(projecao, _esquema);
        Servicos.Repositorio.ObterComConfiguracaoAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns(Processo);
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        AnalisarRetificacaoQuery consulta = Consulta(Comando(enviado, null));
        if (tipoDoAto is not null) consulta = consulta with { TipoAtoCodigo = tipoDoAto };
        return await Analise(acesso).AnalisarAsync(consulta, CancellationToken.None);
    }

    /// <summary>O cadastro de tipos de documento de agora, tanto o da leitura do documento quanto o do congelamento.</summary>
    public void ComTiposDeDocumentoNoCadastro(params TipoDocumentoView[] tipos)
    {
        Servicos.CadastrosDaRetificacao.TiposDeDocumento.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(tipos);
        ITipoDocumentoReader leitor = Substitute.For<ITipoDocumentoReader>();
        leitor.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns(tipos);
        Servicos.ComTiposDocumento(leitor);
    }

    /// <summary>Inclui no documento, na posição dada, uma exigência que não declara formatos nem tamanho máximo.</summary>
    public static void IncluirSemArquivoDeclarado(JsonObject documento, int posicao, string chave, string tipoDocumentoCodigo)
    {
        JsonArray exigencias = documento["documentosExigidos"]!["exigencias"]!.AsArray();
        JsonArray regras = documento["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();
        JsonObject exigencia = (JsonObject)exigencias.Single(static e => e!["chave"]!.GetValue<string>() == ChaveDaPublicada)!.DeepClone();
        JsonObject regra = (JsonObject)regras.Single(static r => r!["exigenciaChave"]!.GetValue<string>() == ChaveDaPublicada)!.DeepClone();
        (exigencia["chave"], exigencia["tipoDocumentoCodigo"], regra["exigenciaChave"]) = (chave, tipoDocumentoCodigo, chave);
        exigencia.Remove("formatosPermitidos");
        exigencia.Remove("tamanhoMaximoBytes");
        exigencias.Insert(posicao, exigencia);
        regras.Add(regra);
    }

    private RetificarProcessoSeletivoCommand Comando(JsonObject enviado, EditalDeclarado? edital) =>
        new(Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Ajuste das exigências",
            edital ?? new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());

    private AnaliseDaRetificacao Analise(IVerificadorDeAcesso acesso)
    {
        ConferenciaDaAnaliseDaRetificacao conferencia = new(Servicos.Comparacao, Servicos.LeituraDoInstante(), Servicos.AtoEDocumento(), Servicos.Repositorio, Servicos.Aplicacao(), Servicos.Conferencia(), Servicos.AssinantesDasFasesNaAnalise());
        return new(Servicos.Repositorio, acesso, Servicos.UnitOfWork, Servicos.LeituraDoPedido(_esquema), Servicos.LeituraDaBase(), conferencia);
    }

    private static AnalisarRetificacaoQuery Consulta(RetificarProcessoSeletivoCommand comando) =>
        new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!),
            comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);
}
