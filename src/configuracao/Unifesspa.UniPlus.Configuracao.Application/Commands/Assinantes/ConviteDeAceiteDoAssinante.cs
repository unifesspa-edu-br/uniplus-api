namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O convite de aceite do papel de assinante: lê a unidade de agora, prepara o aviso que substitui o anterior ainda não
/// iniciado e o entrega como pedido durável, na transação da gravação do cadastro.
/// </summary>
public sealed class ConviteDeAceiteDoAssinante(
    IUnidadeReader unidades, IRegistroDePedidosDeEmail registro, IOptions<OpcoesDoConviteDeAssinante> opcoes)
{
    /// <summary>
    /// Lê a unidade viva sem cache e recusa a unidade inexistente ou excluída no campo informado.
    /// </summary>
    public async Task<Result<UnidadeView>> UnidadeAtivaAsync(Guid unidadeId, string campo, CancellationToken cancellationToken)
    {
        UnidadeView? unidade = await unidades.ObterPorIdSemCacheAsync(unidadeId, cancellationToken).ConfigureAwait(false);
        return unidade is null
            ? Result<UnidadeView>.ValidationFailure([RecusasDoCadastroDeAssinantes.UnidadeNaoAtiva(campo)])
            : Result<UnidadeView>.Success(unidade);
    }

    /// <summary>
    /// Cancela o aviso anterior que ainda não começou a ser enviado, guarda o novo no cadastro e devolve o e-mail. O
    /// pedido só é gravado por <see cref="EntregarAsync"/>, depois de o cadastro ser gravado.
    /// </summary>
    public async Task<EnviarEmail> PrepararAsync(PessoaCadastradaParaAssinar pessoa, UnidadeView unidade, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        ArgumentNullException.ThrowIfNull(unidade);
        await CancelarEmAbertoAsync(pessoa, cancellationToken).ConfigureAwait(false);
        Guid pedidoId = AvisosDoConviteDeAssinante.IdentificadorDoPedido(pessoa.Id, pessoa.VersaoDoCadastro + 1);
        pessoa.RegistrarAvisoDeAceite(pedidoId);
        string link = AvisosDoConviteDeAssinante.Link(opcoes.Value.BaseUrl, pessoa.ReferenciaDoConvite);
        return AvisosDoConviteDeAssinante.Montar(pedidoId, pessoa.Email, unidade.Nome, link);
    }

    public Task<IReadOnlyList<object>> EntregarAsync(EnviarEmail aviso, CancellationToken cancellationToken) =>
        registro.ConverterAsync([aviso], cancellationToken);

    public async Task CancelarEmAbertoAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        if (pessoa.AvisoDeAceiteEmAberto is { } emAberto)
        {
            await registro.CancelarNaoIniciadosAsync([emAberto], cancellationToken).ConfigureAwait(false);
        }
    }
}
