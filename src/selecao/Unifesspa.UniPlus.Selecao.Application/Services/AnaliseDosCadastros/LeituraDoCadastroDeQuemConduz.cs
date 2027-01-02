namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O começo do que quem conduz a banca de análise faz sobre um cadastro: confere que a pessoa conduz, acha o cadastro e decide o
/// acesso à inscrição dele, sem ler o conteúdo.
/// </summary>
public sealed class LeituraDoCadastroDeQuemConduz(
    QuemLeOsCadastros quemLe, ICadastrosDaBancaReader reader, AcessoAoCadastro acessoAoCadastro)
{
    internal async Task<Result<CadastroPermitido>> LerAsync(
        AtoAutorizadoDaBanca ato, Guid processoSeletivoId, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        Result<LeitorDosCadastros> leitor = await quemLe
            .IdentificarQuemConduzAsync(ato, processoSeletivoId, cancellationToken).ConfigureAwait(false);

        // Quem deixou de conduzir depois de a rota decidir o acesso não lê nada.
        return leitor.IsFailure
            ? Result<CadastroPermitido>.ValidationFailure(leitor.Errors)
            : await LerDoCadastroAsync(ato, leitor.Value!, avaliacaoId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroPermitido>> LerDoCadastroAsync(
        AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        CadastroRecebido? cadastro = await reader
            .ObterAsync(leitor.Visiveis, avaliacaoId, cancellationToken).ConfigureAwait(false);
        return cadastro is null
            ? Result<CadastroPermitido>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await LerComAcessoAsync(ato, leitor, cadastro, cancellationToken).ConfigureAwait(false);
    }

    // O acesso à inscrição, com a permissão de conduzir, se decide e registra antes de ler o que o cadastro traz.
    private async Task<Result<CadastroPermitido>> LerComAcessoAsync(
        AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor, CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        DomainError? semAcesso = await acessoAoCadastro.RecusaDoAcessoAInscricaoAsync(
            ato, cadastro.Encaminhamento, PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false);
        if (semAcesso is not null)
        {
            return Result<CadastroPermitido>.Failure(semAcesso);
        }

        Result<CadastroNaVersao> naVersao = await acessoAoCadastro
            .NaVersaoDaChamadaAsync(cadastro, BancaQueAnalisaCadastros.QueAnalisa, cancellationToken).ConfigureAwait(false);
        return naVersao.IsFailure
            ? Result<CadastroPermitido>.ValidationFailure(naVersao.Errors)
            : Result<CadastroPermitido>.Success(new(leitor, cadastro, naVersao.Value!));
    }
}
