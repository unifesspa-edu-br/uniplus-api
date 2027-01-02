namespace Unifesspa.UniPlus.Selecao.ArchTests;

using System.Diagnostics.CodeAnalysis;

using ArchUnitNET.Domain;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

using ReflectionAssembly = System.Reflection.Assembly;

/// <summary>
/// Uma resposta que cita recusas sem ser ela mesma a recusa leva o código público de cada uma. A lista nova que ninguém traduzir
/// faz este teste falhar.
/// </summary>
public sealed class RecusasCitadasNaRespostaTests
{
    private const string CodigoDoDominio = "AvaliacaoDaConvocacao.ResultadoPublicado";

    // O código do item e o do aviso da conferência de publicação identificam o que se conferiu; não são o código de um erro.
    private static readonly string[] NaoSaoRecusas = [typeof(ItemConformidadeDto).FullName!, typeof(AvisoConformidadeDto).FullName!];

    private static readonly ReflectionAssembly Aplicacao = typeof(ItemConformidadeDto).Assembly;

    private static readonly string[] Recusas = RecusasDaAplicacao();

    private static readonly Dictionary<(string Resposta, string Lista), Func<IEnumerable<string>>> Traducoes = new()
    {
        [(typeof(CadastroAbertoDto).FullName!, nameof(CadastroAbertoDto.ImpedimentosDoParecer))] = static () =>
            CadastroTraduzido().ImpedimentosDoParecer!.Select(static recusa => recusa.Codigo),
        [(typeof(CadastroAbertoDto).FullName!, nameof(CadastroAbertoDto.ImpedimentosDaDevolucao))] = static () =>
            CadastroTraduzido().ImpedimentosDaDevolucao!.Select(static recusa => recusa.Codigo),
        [(typeof(PreAnaliseDoConvocadoDto).FullName!, nameof(PreAnaliseDoConvocadoDto.ImpedimentosDaDevolucao))] = static () =>
            PreAnaliseDoConvocadoTraduzida().ImpedimentosDaDevolucao.Select(static recusa => recusa.Codigo),
        [(typeof(PreAnaliseDoCadastroDto).FullName!, nameof(PreAnaliseDoCadastroDto.ImpedimentosDaConclusao))] = static () =>
            CadastroTraduzido().PreAnalise!.ImpedimentosDaConclusao.Select(static recusa => recusa.Codigo),
        [(typeof(PreAnaliseDoCadastroDto).FullName!, nameof(PreAnaliseDoCadastroDto.ImpedimentosDaReabertura))] = static () =>
            CadastroTraduzido().PreAnalise!.ImpedimentosDaReabertura.Select(static recusa => recusa.Codigo),
        [(typeof(FormularioDaConvocacaoResumoDto).FullName!, nameof(FormularioDaConvocacaoResumoDto.ImpedimentosDoEnvio))] = static () =>
            FormularioTraduzido().ImpedimentosDoEnvio.Select(static recusa => recusa.Codigo),
        [(typeof(SituacaoDaClassificacaoDoItemDto).FullName!, nameof(SituacaoDaClassificacaoDoItemDto.Causas))] = static () =>
            SituacaoTraduzida().Causas!.Select(static recusa => recusa.Codigo),
        [(typeof(SituacaoDaImportacaoDasNotasDto).FullName!, nameof(SituacaoDaImportacaoDasNotasDto.Impedimentos))] = static () =>
            ImportacaoTraduzida().Impedimentos.Select(static recusa => recusa.Codigo),
        [(typeof(SituacaoDaImportacaoDasNotasDto).FullName!, nameof(SituacaoDaImportacaoDasNotasDto.Avisos))] = static () =>
            ImportacaoTraduzida().Avisos!.Select(static recusa => recusa.Codigo),
        [(typeof(ImpedimentosDaPublicacaoDoResultadoDto).FullName!, nameof(ImpedimentosDaPublicacaoDoResultadoDto.Causas))] = static () =>
            ImpedimentosTraduzidos().Causas.Select(static recusa => recusa.Codigo),
        [(typeof(ImpedimentosDaPublicacaoDoResultadoDto).FullName!,
            nameof(ImpedimentosDaPublicacaoDoResultadoDto.ImpedimentosDaPrimeiraPublicacao))] = static () =>
            ImpedimentosTraduzidos().ImpedimentosDaPrimeiraPublicacao!.Select(static recusa => recusa.Codigo),
        [(typeof(SituacaoDosPareceresDto).FullName!, nameof(SituacaoDosPareceresDto.MotivoDeNaoAceitar))] = static () =>
            [PareceresTraduzidos().MotivoDeNaoAceitar!.Codigo],
        [(typeof(SituacaoDosPareceresDto).FullName!, nameof(SituacaoDosPareceresDto.MotivoDeNaoAceitarApontamento))] = static () =>
            [PareceresTraduzidos().MotivoDeNaoAceitarApontamento!.Codigo],
        [(typeof(MinhaParticipacaoDto).FullName!, nameof(MinhaParticipacaoDto.ImpedimentosDoVoto))] = static () =>
            ParticipacaoTraduzida().ImpedimentosDoVoto.Select(static recusa => recusa.Codigo),
        [(typeof(MinhaParticipacaoDto).FullName!, nameof(MinhaParticipacaoDto.ImpedimentosDoEncerramento))] = static () =>
            ParticipacaoTraduzida().ImpedimentosDoEncerramento.Select(static recusa => recusa.Codigo),
        [(typeof(MinhaParticipacaoDto).FullName!, nameof(MinhaParticipacaoDto.ImpedimentosDoParecer))] = static () =>
            ParticipacaoTraduzida().ImpedimentosDoParecer.Select(static recusa => recusa.Codigo),
        [(typeof(ParticipacaoNoJulgamentoDto).FullName!, nameof(ParticipacaoNoJulgamentoDto.ImpedimentosDoEncerramento))] = static () =>
            JulgamentoTraduzido().MinhaParticipacao.ImpedimentosDoEncerramento!.Select(static recusa => recusa.Codigo),
        [(typeof(JulgamentoDeRecursoParaABancaDto).FullName!, nameof(JulgamentoDeRecursoParaABancaDto.ImpedimentoDasNotas))] = static () =>
            [JulgamentoTraduzido().ImpedimentoDasNotas!.Codigo],
        [(typeof(ConferenciaDoResultadoPreliminarDto).FullName!, nameof(ConferenciaDoResultadoPreliminarDto.Impedimentos))] = static () =>
            ConferenciaTraduzida().Impedimentos.Select(static recusa => recusa.Codigo),
        [(typeof(RecursoDaInscricaoDto).FullName!, nameof(RecursoDaInscricaoDto.Impedimento))] = static () =>
            [RecursoTraduzido().Impedimento!.Codigo],
        [(typeof(ReexameAbertoDto).FullName!, nameof(ReexameAbertoDto.Impedimentos))] = static () =>
            ReexameTraduzido().Impedimentos.Select(static recusa => recusa.Codigo),
    };

    // Controle: uma lista de recusas declarada fora da aplicação também é encontrada pela varredura.
    private interface IRespostaComListaSemTraducao
    {
        IReadOnlyList<CausaDoImpedimentoDoCalculoDto> Causas { get; }
    }

    [Fact(DisplayName = "Toda recusa citada no corpo de uma resposta sai com o código público")]
    public void RecusaCitadaNaResposta_SaiComOCodigoPublico()
    {
        (string Resposta, string Lista, string Recusa)[] citacoes = Citacoes(Aplicacao);
        string[] publicos = [$"uniplus.{CodigoDoDominio}"];

        Recusas.Should().NotBeEmpty();
        citacoes.Select(static c => c.Recusa).Distinct().Should().BeEquivalentTo(Recusas, "toda recusa citada chega ao corpo por uma lista");
        citacoes.Select(static c => (c.Resposta, c.Lista)).Should().BeEquivalentTo(Traducoes.Keys,
            "cada lista de recusas precisa de tradução em {0} e de um exemplo aqui", nameof(RecusasCitadasComCodigoPublico));
        foreach (((string resposta, string lista), Func<IEnumerable<string>> traduzidos) in Traducoes)
        {
            traduzidos().Should().Equal(publicos, "{0}.{1} precisa sair traduzida", resposta, lista);
        }
    }

    [Fact(DisplayName = "A varredura encontra a lista de recusas declarada em qualquer resposta")]
    public void ListaSemTraducao_EEncontrada() =>
        Citacoes(typeof(RecusasCitadasNaRespostaTests).Assembly).Should().Contain((
            typeof(IRespostaComListaSemTraducao).FullName!,
            nameof(IRespostaComListaSemTraducao.Causas),
            typeof(CausaDoImpedimentoDoCalculoDto).FullName!));

    private static PropertyMember[] Propriedades(ReflectionAssembly assembly) =>
        [.. PropertyMembers().That().AreDeclaredIn(Types().That().ResideInAssembly(assembly)).GetObjects(ArquiteturaDaSelecao.Produto)];

    private static string[] RecusasDaAplicacao() =>
    [
        .. Propriedades(Aplicacao).GroupBy(static p => p.DeclaringType.FullName)
            .Where(static tipo => TemTexto(tipo, "Codigo") && TemTexto(tipo, "Mensagem"))
            .Select(static tipo => tipo.Key).Except(NaoSaoRecusas),
    ];

    private static bool TemTexto(IEnumerable<PropertyMember> propriedades, string nome) =>
        propriedades.Any(p => p.Name == nome && p.Type.FullName == typeof(string).FullName);

    private static (string Resposta, string Lista, string Recusa)[] Citacoes(ReflectionAssembly assembly) =>
    [
        .. Propriedades(assembly).SelectMany(static p => p.GenericArguments.Select(static a => a.Type.FullName).Append(p.Type.FullName)
            .Where(Recusas.Contains).Select(recusa => (p.DeclaringType.FullName, p.Name, recusa))),
    ];

    private static CadastroAbertoDto CadastroTraduzido() => new CadastroAbertoDto(
        Guid.Empty, string.Empty, null, null!, null!, string.Empty, false, null, string.Empty)
    {
        MotivosDeDecisao = [],
        ItensDeConferencia = [],
        Itens = [],
        DadosDeclarados = [],
        DadosCalculados = [],
        ImpedimentosDoParecer = [new(CodigoDoDominio, string.Empty)],
        ImpedimentosDaDevolucao = [new(CodigoDoDominio, string.Empty)],
        PreAnalise = new([], []) { ImpedimentosDaConclusao = [new(CodigoDoDominio, string.Empty)], ImpedimentosDaReabertura = [new(CodigoDoDominio, string.Empty)] },
    }.ComCodigosPublicos(new CatalogoQueMarca());

    private static PreAnaliseDoConvocadoDto PreAnaliseDoConvocadoTraduzida() =>
        new PreAnaliseDoConvocadoDto(Guid.Empty, string.Empty, string.Empty, [new(CodigoDoDominio, string.Empty)], [])
            .ComCodigosPublicos(new CatalogoQueMarca());

    private static SituacaoDaClassificacaoDoItemDto SituacaoTraduzida() =>
        new SituacaoDaClassificacaoDoItemDto(default!, null, null, null, [new(CodigoDoDominio, string.Empty)], default)
            .ComCodigosPublicos(new CatalogoQueMarca());

    private static SituacaoDaImportacaoDasNotasDto ImportacaoTraduzida() =>
        new SituacaoDaImportacaoDasNotasDto(
            false, null, [new(CodigoDoDominio, string.Empty)], [new(CodigoDoDominio, string.Empty)], null!, null!, default)
            .ComCodigosPublicos(new CatalogoQueMarca());

    private static ImpedimentosDaPublicacaoDoResultadoDto ImpedimentosTraduzidos() =>
        new ImpedimentosDaPublicacaoDoResultadoDto(false, default!, [new(CodigoDoDominio, string.Empty)], null, null,
            [new(CodigoDoDominio, string.Empty)], default).ComCodigosPublicos(new CatalogoQueMarca());

    private static SituacaoDosPareceresDto PareceresTraduzidos() =>
        new SituacaoDosPareceresDto(Guid.Empty, string.Empty, default!, null, false, false, new(CodigoDoDominio, string.Empty),
            false, new(CodigoDoDominio, string.Empty), null, [], [])
            .ComCodigosPublicos(new CatalogoQueMarca());

    private static ConferenciaDoResultadoPreliminarDto ConferenciaTraduzida() =>
        new ConferenciaDoResultadoPreliminarDto(Guid.Empty, 0, string.Empty, 0, default, default!, default!, [], 0, false)
        {
            Impedimentos = [new(CodigoDoDominio, string.Empty)],
        }.ComCodigosPublicos(new CatalogoQueMarca());

    private static MinhaParticipacaoDto ParticipacaoTraduzida() =>
        VotacaoComRecusas().ComCodigosPublicos(new CatalogoQueMarca()).MinhaParticipacao;

    private static VotacaoDaAvaliacaoDto VotacaoComRecusas() => new()
    {
        NumeroDaVotacao = 1,
        Situacao = default!,
        EncerraSozinha = false,
        VotosNecessarios = 0,
        VotosRegistrados = 0,
        Faltam = 0,
        Lugares = [],
        MinhaParticipacao = ParticipacaoComRecusas(),
    };

    private static MinhaParticipacaoDto ParticipacaoComRecusas() => new()
    {
        PodeVotar = false,
        ImpedimentosDoVoto = [new(CodigoDoDominio, string.Empty)],
        Conduz = false,
        PodeEncerrar = false,
        ImpedimentosDoEncerramento = [new(CodigoDoDominio, string.Empty)],
        PodeRegistrarParecer = false,
        ImpedimentosDoParecer = [new(CodigoDoDominio, string.Empty)],
    };

    private static JulgamentoDeRecursoParaABancaDto JulgamentoTraduzido() => new JulgamentoDeRecursoParaABancaDto(
        Guid.Empty, null!, null, null!, null!, default, default, default!, null,
        new(null, null, false, true, false) { ImpedimentosDoEncerramento = [new(CodigoDoDominio, string.Empty)] },
        null, false, [], null)
    {
        ImpedimentoDasNotas = new(CodigoDoDominio, string.Empty),
    }.ComCodigosPublicos(new CatalogoQueMarca());

    private static RecursoDaInscricaoDto RecursoTraduzido() =>
        new RecursoDaInscricaoDto(Guid.Empty, null!, null!, [], null, false, false, new(CodigoDoDominio, string.Empty))
            .ComCodigosPublicos(new CatalogoQueMarca());

    private static FormularioDaConvocacaoResumoDto FormularioTraduzido() => new FormularioDaConvocacaoResumoDto(
        default!, default!, default!, default!, default!, default!, default!, default!, default!, default!, default!, default!,
        [new(CodigoDoDominio, string.Empty)], default!, default!)
        .ComCodigosPublicos(new CatalogoQueMarca());

    private static ReexameAbertoDto ReexameTraduzido() =>
        new ReexameAbertoDto(Guid.Empty, string.Empty, default!)
        {
            Itens = [],
            Motivos = [],
            Impedimentos = [new(CodigoDoDominio, string.Empty)],
        }.ComCodigosPublicos(new CatalogoQueMarca());

    private sealed class CatalogoQueMarca : IDomainErrorMapper
    {
        public bool TryGetMapping(string code, [MaybeNullWhen(false)] out DomainErrorMapping mapping)
        {
            mapping = new DomainErrorMapping(422, $"uniplus.{code}", "Recusa");
            return true;
        }

        public string GetProblemTypeUri(string code) => code;
    }
}
