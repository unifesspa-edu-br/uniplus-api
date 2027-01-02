namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

/// <summary>
/// A aplicação nomeia a recusa como o domínio. A resposta que cita recusas sem ser ela mesma a recusa leva o mesmo código que a recusa
/// levaria, e a tradução dessas listas fica aqui.
/// </summary>
public static class RecusasCitadasComCodigoPublico
{
    public static CadastroAbertoDto ComCodigosPublicos(this CadastroAbertoDto cadastro, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(cadastro);
        return cadastro with
        {
            ImpedimentosDoParecer = cadastro.ImpedimentosDoParecer is { } doParecer
                ? [.. doParecer.Select(impedimento => impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })]
                : null,
            ImpedimentosDaDevolucao = cadastro.ImpedimentosDaDevolucao is { } daDevolucao ? Publicos(daDevolucao, mapper) : null,
            PreAnalise = cadastro.PreAnalise?.ComCodigosPublicos(mapper),
        };
    }

    public static PreAnaliseDoConvocadoDto ComCodigosPublicos(this PreAnaliseDoConvocadoDto preAnalise, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(preAnalise);
        return preAnalise with { ImpedimentosDaDevolucao = Publicos(preAnalise.ImpedimentosDaDevolucao, mapper) };
    }

    public static PreAnaliseDoCadastroDto ComCodigosPublicos(this PreAnaliseDoCadastroDto preAnalise, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(preAnalise);
        return preAnalise with
        {
            ImpedimentosDaConclusao = [.. preAnalise.ImpedimentosDaConclusao.Select(impedimento =>
                impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })],
            ImpedimentosDaReabertura = [.. preAnalise.ImpedimentosDaReabertura.Select(impedimento =>
                impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })],
        };
    }

    public static JulgamentoDeRecursoParaABancaDto ComCodigosPublicos(
        this JulgamentoDeRecursoParaABancaDto julgamento, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        ParticipacaoNoJulgamentoDto minha = julgamento.MinhaParticipacao;
        return julgamento with
        {
            MinhaParticipacao = minha with
            {
                ImpedimentosDoEncerramento = minha.ImpedimentosDoEncerramento is { } doEncerramento
                    ? Publicos(doEncerramento, mapper)
                    : null,
            },
            ImpedimentoDasNotas = julgamento.ImpedimentoDasNotas is { } notas ? notas with { Codigo = Publico(notas.Codigo, mapper) } : null,
        };
    }

    public static SituacaoDaClassificacaoDoItemDto ComCodigosPublicos(this SituacaoDaClassificacaoDoItemDto situacao, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(situacao);
        return situacao with
        {
            Causas = situacao.Causas is { } causas ? Publicos(causas, mapper) : null,
        };
    }

    public static ImpedimentosDaPublicacaoDoResultadoDto ComCodigosPublicos(
        this ImpedimentosDaPublicacaoDoResultadoDto impedimentos, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(impedimentos);
        return impedimentos with
        {
            Causas = Publicas(impedimentos.Causas, mapper),
            ImpedimentosDaPrimeiraPublicacao = impedimentos.ImpedimentosDaPrimeiraPublicacao is { } daPrimeira ? Publicas(daPrimeira, mapper) : null,
        };
    }

    public static SituacaoDosPareceresDto ComCodigosPublicos(this SituacaoDosPareceresDto situacao, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(situacao);
        return situacao with
        {
            MotivoDeNaoAceitar = situacao.MotivoDeNaoAceitar is { } motivo ? motivo with { Codigo = Publico(motivo.Codigo, mapper) } : null,
            MotivoDeNaoAceitarApontamento = situacao.MotivoDeNaoAceitarApontamento is { } doApontamento
                ? doApontamento with { Codigo = Publico(doApontamento.Codigo, mapper) }
                : null,
        };
    }

    public static ConferenciaDoResultadoPreliminarDto ComCodigosPublicos(this ConferenciaDoResultadoPreliminarDto conferencia, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(conferencia);
        return conferencia with
        {
            Impedimentos = [.. conferencia.Impedimentos.Select(impedimento => impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })],
        };
    }

    public static VotacaoDaAvaliacaoDto ComCodigosPublicos(this VotacaoDaAvaliacaoDto votacao, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(votacao);
        return votacao with { MinhaParticipacao = votacao.MinhaParticipacao.ComCodigosPublicos(mapper) };
    }

    public static MinhaParticipacaoDto ComCodigosPublicos(this MinhaParticipacaoDto participacao, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(participacao);
        return participacao with
        {
            ImpedimentosDoVoto = Publicos(participacao.ImpedimentosDoVoto, mapper),
            ImpedimentosDoEncerramento = Publicos(participacao.ImpedimentosDoEncerramento, mapper),
            ImpedimentosDoParecer = Publicos(participacao.ImpedimentosDoParecer, mapper),
        };
    }

    public static SituacaoDaImportacaoDasNotasDto ComCodigosPublicos(this SituacaoDaImportacaoDasNotasDto situacao, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(situacao);
        return situacao with
        {
            Impedimentos = Publicos(situacao.Impedimentos, mapper),
            Avisos = situacao.Avisos is { } avisos ? Publicos(avisos, mapper) : null,
        };
    }

    private static CausaDoImpedimentoDoCalculoDto[] Publicos(IReadOnlyList<CausaDoImpedimentoDoCalculoDto> causas, IDomainErrorMapper mapper) =>
        [.. causas.Select(causa => causa with { Codigo = Publico(causa.Codigo, mapper) })];

    private static ImpedimentoDoAtoDto[] Publicos(IReadOnlyList<ImpedimentoDoAtoDto> impedimentos, IDomainErrorMapper mapper) =>
        [.. impedimentos.Select(impedimento => impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })];

    private static CausaDoImpedimentoDaPublicacaoDto[] Publicas(
        IReadOnlyList<CausaDoImpedimentoDaPublicacaoDto> causas, IDomainErrorMapper mapper) =>
        [.. causas.Select(causa => causa with { Codigo = Publico(causa.Codigo, mapper) })];

    public static FormularioDaConvocacaoResumoDto ComCodigosPublicos(this FormularioDaConvocacaoResumoDto formulario, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(formulario);
        return formulario with
        {
            ImpedimentosDoEnvio = [.. formulario.ImpedimentosDoEnvio.Select(impedimento =>
                impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })],
        };
    }

    public static RecursoDaInscricaoDto ComCodigosPublicos(this RecursoDaInscricaoDto recurso, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(recurso);
        return recurso with
        {
            Impedimento = recurso.Impedimento is { } impedimento
                ? impedimento with { Codigo = Publico(impedimento.Codigo, mapper) }
                : null,
        };
    }

    public static ReexameAbertoDto ComCodigosPublicos(this ReexameAbertoDto reexame, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(reexame);
        return reexame with
        {
            Impedimentos = [.. reexame.Impedimentos.Select(impedimento =>
                impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })],
        };
    }

    private static string Publico(string codigo, IDomainErrorMapper mapper) => DomainErrorProblemDetailsFactory.CodigoPublicoDe(codigo, mapper);
}
