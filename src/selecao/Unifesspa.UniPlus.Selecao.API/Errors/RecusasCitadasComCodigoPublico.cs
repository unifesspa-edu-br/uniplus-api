namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;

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
            ImpedimentosDoParecer = [.. cadastro.ImpedimentosDoParecer.Select(impedimento =>
                impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })],
            ImpedimentosDaDevolucao = cadastro.ImpedimentosDaDevolucao is { } daDevolucao
                ? [.. daDevolucao.Select(impedimento => impedimento with { Codigo = Publico(impedimento.Codigo, mapper) })]
                : null,
        };
    }

    public static SituacaoDaClassificacaoDoItemDto ComCodigosPublicos(this SituacaoDaClassificacaoDoItemDto situacao, IDomainErrorMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(situacao);
        return situacao with
        {
            Causas = situacao.Causas is { } causas ? [.. causas.Select(causa => causa with { Codigo = Publico(causa.Codigo, mapper) })] : null,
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

    private static string Publico(string codigo, IDomainErrorMapper mapper) => DomainErrorProblemDetailsFactory.CodigoPublicoDe(codigo, mapper);
}
