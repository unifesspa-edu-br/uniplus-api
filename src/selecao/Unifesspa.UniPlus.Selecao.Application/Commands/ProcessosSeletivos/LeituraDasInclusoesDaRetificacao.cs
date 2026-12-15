namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê os cadastros citados pelas inclusões e exigências e resolve as partes novas.</summary>
public sealed class LeituraDasInclusoesDaRetificacao(LeituraDosCadastrosCitados cadastros)
{
    internal async Task<Result<InclusoesDaRetificacaoLidas>> LerAsync(
        DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, InstanteDoComando instante, CancellationToken cancellationToken, int numeroDaVersaoQueNasce = 0, bool mudamAsExigencias = true, IReadOnlyList<MotivoNoDocumento>? publicados = null)
    {
        Result<CadastrosCitadosNoDocumento> lidos = await cadastros.LerAsync(
            CodigosCitadosNoDocumento.NasInclusoes(declaracoes, configuracao, mudamAsExigencias, publicados), instante, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<InclusoesDaRetificacaoLidas>.Failure(lidos.Error!)
            : Result<InclusoesDaRetificacaoLidas>.Success(new(lidos.Value!, InclusoesDaRetificacao.Ler(declaracoes, lidos.Value!, configuracao, numeroDaVersaoQueNasce, publicados) with
            { BancasIncluidas = BancasIncluidasNaRetificacao.Ler(declaracoes, lidos.Value!, configuracao) }));
    }
}

internal sealed record InclusoesDaRetificacaoLidas(CadastrosCitadosNoDocumento Cadastros, InclusoesLidas Inclusoes);
