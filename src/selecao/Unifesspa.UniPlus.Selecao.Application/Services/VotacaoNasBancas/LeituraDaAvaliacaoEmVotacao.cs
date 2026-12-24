namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A avaliação que a pessoa pode ler, na banca que decide por votação o cadastro dela.</summary>
/// <param name="Cadastro">Quem lê, o cadastro e a banca na versão da configuração que a chamada segue.</param>
internal sealed record AvaliacaoEmVotacao(CadastroPermitido Cadastro)
{
    internal LeitorDosCadastros Leitor => Cadastro.Leitor;

    internal AvaliacaoDaConvocacao Avaliacao => Cadastro.Recebido.Avaliacao;

    internal EncaminhamentoDaConvocacao Encaminhamento => Cadastro.Recebido.Encaminhamento;

    internal RegraDeDeliberacao Regra => Cadastro.NaVersao.Banca.RegraDeDeliberacao!;
}

/// <summary>Lê, antes de qualquer bloqueio, a avaliação da votação para quem a consulta ou pratica um ato sobre ela.</summary>
public sealed class LeituraDaAvaliacaoEmVotacao(AcessoAoCadastro acesso)
{
    /// <summary>
    /// A avaliação, depois de conferir que a pessoa abre o cadastro e de decidir e registrar, com a permissão informada, o acesso à
    /// inscrição. O cadastro de banca que não vota responde como o que não existe.
    /// </summary>
    internal async Task<Result<AvaliacaoEmVotacao>> LerAsync(
        PedidoNaVotacao pedido, PermissionRequirement permissao, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> cadastro = await acesso.ExigirEmVotacaoAsync(
            pedido.AtoAutorizado, pedido.ProcessoSeletivoId, pedido.AvaliacaoId, permissao, cancellationToken).ConfigureAwait(false);
        return cadastro.IsFailure
            ? Result<AvaliacaoEmVotacao>.Failure(cadastro.Error!)
            : Result<AvaliacaoEmVotacao>.Success(new(cadastro.Value!));
    }
}
