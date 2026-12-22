namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DestinosDasConvocacoes;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using DocumentoDaVersao = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado;

/// <summary>
/// Um processo com as versões publicadas que o teste declarar, em que a inscrição pergunta a cor ou raça, e as inscrições
/// enviadas com a resposta de cada uma. As pessoas são fictícias e só têm identificador.
/// </summary>
internal sealed class CenarioDosDestinos
{
    internal const string CorOuRaca = "COR_RACA";
    private const string Esquema = "0.0.1";
    private static readonly DateTimeOffset Instante = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] CoresOuRacas = ["BRANCA", "PRETA", "PARDA", "AMARELA", "INDIGENA"];

    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly Dictionary<Guid, ResumoDaInscricaoDoProcesso> _resumos = [];
    private readonly Dictionary<Guid, string?> _respostas = [];
    private readonly List<VersaoConfiguracao> _versoes = [];

    internal CenarioDosDestinos()
    {
        _codecs.LeAVersao(Esquema).Returns(true);
        _processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _versoes.ToList());
        Inscricoes.ObterResumosAsync(ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<ResumoDaInscricaoDoProcesso>)[.. chamada.Arg<IReadOnlyList<Guid>>().Where(_resumos.ContainsKey).Select(id => _resumos[id])]);
        Respostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidasParaOEnquadramento>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(Lida)]);
    }

    internal Guid ProcessoId { get; } = Guid.CreateVersion7();

    internal IInscricaoRepository Inscricoes { get; } = Substitute.For<IInscricaoRepository>();

    internal ILeitorDasRespostasDoEnquadramento Respostas { get; } = Substitute.For<ILeitorDasRespostasDoEnquadramento>();

    /// <summary>Publica uma versão, que sucede a anterior, com a fase, as etapas e as modalidades de cada banca.</summary>
    internal Guid Publicar(FaseCronograma fase, IReadOnlyList<EtapaProcesso> etapas, IReadOnlyDictionary<string, string[]?> atende,
        Obrigatoriedade? perguntaDaCorOuRaca = null, bool perguntaACorOuRaca = true)
    {
        DocumentoDaVersao documento = new([(byte)(_versoes.Count + 1)], Esquema, "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(ProcessoId, documento, Guid.CreateVersion7(), "conta-de-teste", Instante)
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "conta-de-teste", Instante.AddDays(_versoes.Count));
        ConfiguracaoPublicada configuracao = BancasDaChamadaDeTeste.Configuracao(
            fase, etapas, atende, ComInscricao(perguntaACorOuRaca ? perguntaDaCorOuRaca ?? Obrigatoriedade.Sempre : null));
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(configuracao,
            DadosEdital.Criar("001/2027", Instante, Instante.AddDays(30), Guid.CreateVersion7()).Value!, new string('a', 64), "America/Belem", null, null,
            new DadosDeCatalogoDaConfiguracaoPublicada(ValoresSelecionaveisCongelados: ValoresDaCorOuRaca()))));
        _processos.ObterVersaoDoProcessoAsync(ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _versoes.Add(versao);
        return versao.Id;
    }

    /// <summary>Uma inscrição enviada na versão dada, com a cor ou raça respondida; nula é a pergunta sem resposta gravada.</summary>
    internal Guid Enviar(Guid versaoId, string? corOuRaca = null, SituacaoInscricao situacao = SituacaoInscricao.Enviada)
    {
        Guid id = Guid.CreateVersion7();
        _resumos[id] = new(id, null, situacao, versaoId, null, null, null, null, Instante);
        _respostas[id] = corOuRaca;
        return id;
    }

    internal Task<Result<IReadOnlyList<DestinoDaConvocacao>>> CalcularAsync(Guid versaoId, params (Guid Inscricao, int Posicao, string Modalidade)[] convocacoes) =>
        Servico().CalcularAsync(ProcessoId, BancasDaChamadaDeTeste.ChaveDaFase, versaoId,
            [.. convocacoes.Select(static item => new ConvocacaoAEncaminhar(item.Inscricao, item.Posicao, item.Modalidade))]);

    internal async Task<IReadOnlyList<Guid>> BancasDeAsync(Guid versaoId, Guid inscricao, string modalidade) =>
        (await CalcularAsync(versaoId, (inscricao, 1, modalidade)).ConfigureAwait(false)).Value!.Single().Bancas;

    internal IDestinosDasConvocacoes Servico()
    {
        IResolvedorFusoInstitucional fuso = Substitute.For<IResolvedorFusoInstitucional>();
        fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        return new DestinosDasConvocacoesNaVersao(new(_processos, _codecs), new(Inscricoes,
            new(new(_processos, _codecs), Respostas, new(_processos, _codecs), fuso)));
    }

    /// <param name="corOuRaca">A obrigatoriedade da pergunta; nula, a inscrição não a faz.</param>
    private static ConfiguracaoPublicada ComInscricao(Obrigatoriedade? corOuRaca)
    {
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(2);
        FormularioProcesso formulario = FormularioProcesso.Criar(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            CronogramaDoProcesso.Do([inscricao]), null, FormularioDeTeste.Paginas()).Value!;
        DadoColetado[] dados = corOuRaca is null ? [] : [DadoColetadoDeTeste.Coletando(CorOuRaca, 1).DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(corOuRaca).NaSecao(FormularioDeTeste.Secao).NoFormulario(formulario).Construir()];
        return VersoesPublicadasDeTeste.Versao([formulario], dados, fases: [inscricao]);
    }

    private static Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> ValoresDaCorOuRaca() =>
        new(StringComparer.Ordinal) { [CorOuRaca] = [.. CoresOuRacas.Select(static (codigo, ordem) => new ValorDominioDeclaradoCongelado(codigo, codigo, ordem))] };

    private RespostasLidasParaOEnquadramento Lida(Guid id)
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal);
        if (_respostas[id] is { } corOuRaca) respostas[CorOuRaca] = JsonSerializer.SerializeToElement(corOuRaca);
        return new(id, 1, FormularioDaInscricao.Reidratar(_resumos[id].VersaoFormularioId,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio, null));
    }
}
