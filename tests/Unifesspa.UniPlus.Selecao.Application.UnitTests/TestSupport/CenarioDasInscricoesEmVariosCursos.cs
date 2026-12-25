namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um processo com vários cursos, cujas versões o teste publica com as ofertas e o número de opções de curso que quiser, e as
/// inscrições enviadas nele. O formulário pergunta tudo de que dependem a modalidade, a opção pelas cotas e a faixa etária.
/// </summary>
internal sealed class CenarioDasInscricoesEmVariosCursos
{
    internal const string FaixaEtaria = "FAIXA_ETARIA";
    private const string Nascimento = "DATA_NASCIMENTO";

    private static readonly DateTimeOffset Envio = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] Citados = [ModalidadeDoCandidato.Dado, ModalidadeDoCandidato.DadoSegundaOpcao, OpcaoPelasCotasDaLei.Dado, FaixaEtaria];

    /// <summary>Helena optou pelas cotas da lei e pela reserva para pessoa com deficiência; Bruno, por nenhuma das duas.</summary>
    internal static readonly IReadOnlyDictionary<string, JsonElement> RespostasDaHelena = Respostas(OrigemEscolar.SomentePublica, true, "2001-05-12");
    internal static readonly IReadOnlyDictionary<string, JsonElement> RespostasDoBruno = Respostas(OrigemEscolar.Privada, false, "1969-02-13");

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly Dictionary<Guid, RespostasLidas> _respostas = [];
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();

    /// <summary>Quantas vezes a resolução pediu os dados citados de um contexto recém-montado.</summary>
    internal int ContextosMontados { get; private set; }

    internal Guid Publicar(int opcoesDeCurso, params ConfiguracaoDistribuicaoVagas[] ofertas) =>
        Publicar(Result<EnvelopeReidratado>.Success(new(Configuracao(opcoesDeCurso, ofertas), DadosEdital.Criar("001/2026", Envio, Envio.AddDays(30), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Belem", null, null, new DadosDeCatalogoDaConfiguracaoPublicada())));

    internal Guid PublicarSemLeitura() => Publicar(Result<EnvelopeReidratado>.Failure(new("Teste.VersaoIlegivel", "A versão não se lê.")));

    internal InscricaoNaVersaoFixada Inscrever(Guid versao, Guid? primeira, Guid? segunda, IReadOnlyDictionary<string, JsonElement> respostas)
    {
        Guid id = Guid.CreateVersion7();
        _respostas[id] = new(id, 3, Formulario(versao, OpcoesDeCursoDaInscricao.Reidratar(primeira, segunda), respostas));
        return new(id, versao, primeira, segunda, Envio);
    }

    /// <summary>O resultado de cada inscrição, por extenso, com todas resolvidas na mesma chamada.</summary>
    internal async Task<Dictionary<Guid, string>> ResolverJuntasAsync(IReadOnlyList<InscricaoNaVersaoFixada> inscricoes)
    {
        _processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_versoes);
        PedidoDeDadosDasInscricoes pedido = new(_processoId, _versoes.Count, _ => Citacoes(), inscricoes) { RespostasDiretas = new HashSet<string> { Nascimento } };
        Dictionary<Guid, Result<DadosResolvidosDaInscricao>> resolvidos = (await Resolucao().ResolverAsync(pedido, CancellationToken.None)).Value!;
        return resolvidos.ToDictionary(static r => r.Key, static r => PorExtenso(r.Key, r.Value));
    }

    /// <summary>O resultado de cada inscrição resolvida sozinha, em que nenhuma outra pode influir.</summary>
    internal async Task<Dictionary<Guid, string>> ResolverUmaPorChamadaAsync(IReadOnlyList<InscricaoNaVersaoFixada> inscricoes)
    {
        Dictionary<Guid, string> resolvidas = [];
        foreach (InscricaoNaVersaoFixada inscricao in inscricoes) resolvidas.Add(inscricao.Id, (await ResolverJuntasAsync([inscricao]))[inscricao.Id]);
        return resolvidas;
    }

    private DependenciasDaInscricao.CitacoesDosGatilhos Citacoes()
    {
        ContextosMontados++;
        return new(Citados, [], []);
    }

    private static string PorExtenso(Guid id, Result<DadosResolvidosDaInscricao> resultado) => resultado.IsFailure
        ? $"recusada: {resultado.Error!.Code} {resultado.Error.Message}"
        : string.Join("; ",
        [
            .. Citados.Select(dado => $"{dado}: {resultado.Value!.Dados[dado].Estado} {resultado.Value.Dados[dado].Valor?.GetRawText()}"),
            .. resultado.Value!.CalculadosAGravar.Select(c => $"gravar {c.DadoCodigo} {c.Valor.GetRawText()} de {c.DataDeReferencia:O}, revisão {c.RevisaoLida}, na própria inscrição: {c.InscricaoId == id}"),
            .. resultado.Value.RespostasDiretas.Select(static r => $"resposta {r.Key}: {r.Value.GetRawText()}"),
        ]);

    private ResolucaoDosDadosDasInscricoes Resolucao()
    {
        ILeitorDasRespostasDasInscricoes leitor = Substitute.For<ILeitorDasRespostasDasInscricoes>();
        leitor.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(id => SoAsPedidas(_respostas[id], chamada.Arg<RespostasPedidas>()))]);
        return new(new(_processos, _codecs), leitor, new(_processos, _codecs), new ResolvedorFusoDeTeste());
    }

    // Como a leitura do banco: a resposta que ninguém pediu não vem, e o teste percebe o pedido que faltou.
    private static RespostasLidas SoAsPedidas(RespostasLidas gravadas, RespostasPedidas pedidas)
    {
        PreenchimentoDoCandidato preenchimento = gravadas.Formulario.Preenchimento;
        return gravadas with
        {
            Formulario = Formulario(gravadas.Formulario.VersaoFormularioId, preenchimento.Opcoes,
                preenchimento.Respostas.Where(r => pedidas.Dados.Contains(r.Key)).ToDictionary(StringComparer.Ordinal)),
        };
    }

    private static FormularioDaInscricao Formulario(Guid versao, OpcoesDeCursoDaInscricao opcoes, IReadOnlyDictionary<string, JsonElement> respostas) =>
        FormularioDaInscricao.Reidratar(versao, PreenchimentoDoCandidato.Criar(opcoes, respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio);

    private static Dictionary<string, JsonElement> Respostas(string ondeCursou, bool concorre, string nascimento) => new(StringComparer.Ordinal)
    {
        [OrigemEscolar.DadoOndeCursou] = JsonSerializer.SerializeToElement(ondeCursou),
        [OrigemEscolar.DadoFormaDeConclusao] = JsonSerializer.SerializeToElement(OrigemEscolar.Regular),
        [OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica] = JsonSerializer.SerializeToElement(concorre),
        [OfertasComCotaDeTeste.ConcorrerPcd] = JsonSerializer.SerializeToElement(concorre),
        [Nascimento] = JsonSerializer.SerializeToElement(nascimento),
    };

    private Guid Publicar(Result<EnvelopeReidratado> lida)
    {
        DocumentoCongelado documento = new([1], "0.0.10", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(_processoId, documento, Guid.CreateVersion7(), "sub", Envio)
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "sub", Envio);
        _versoes.Add(versao);
        _codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _codecs.Reidratar(versao).Returns(lida);
        return versao.Id;
    }

    internal static ConfiguracaoPublicada Configuracao(int opcoesDeCurso, params ConfiguracaoDistribuicaoVagas[] ofertas)
    {
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FormularioProcesso formulario = FormularioProcesso.Criar(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            CronogramaDoProcesso.Do([inscricao]), null, FormularioDeTeste.Paginas()).Value!;
        return new(new(ConfiguracaoPublicadaDeTeste.Localidade, null, [inscricao]), DivulgacaoDeTeste.VersaoConforme(Guid.CreateVersion7()).Configuracao.Avaliacao,
            new(ofertas, new(opcoesDeCurso, false), false, null, null, null, null), new([], []),
            new(Perguntas(formulario), [], [formulario], [], [], [], null), new(null, null), null)
        {
            DatasDeReferenciaDosDados = [new(FaixaEtaria, new DateOnly(2026, 3, 20), null)],
        };
    }

    private static DadoColetado[] Perguntas(FormularioProcesso formulario) =>
        [.. new[]
        {
            (Dado: OrigemEscolar.DadoOndeCursou, Tipo: TipoDeCampo.EscolhaUnica),
            (Dado: OrigemEscolar.DadoFormaDeConclusao, Tipo: TipoDeCampo.EscolhaUnica),
            (Dado: OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, Tipo: TipoDeCampo.SimOuNao),
            (Dado: OfertasComCotaDeTeste.ConcorrerPcd, Tipo: TipoDeCampo.SimOuNao),
            (Dado: Nascimento, Tipo: TipoDeCampo.Data),
        }.Select((pergunta, ordem) => DadoColetadoDeTeste.Coletando(pergunta.Dado, ordem).DoTipo(pergunta.Tipo)
            .NaSecao(FormularioDeTeste.Secao).NoFormulario(formulario).Construir())];
}
