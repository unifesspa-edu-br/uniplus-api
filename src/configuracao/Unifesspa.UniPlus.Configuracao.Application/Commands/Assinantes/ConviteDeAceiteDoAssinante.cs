namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;

/// <summary>
/// O convite de aceite do papel de assinante: lê a unidade de agora, prepara o aviso que substitui o anterior ainda não
/// iniciado e o entrega como pedido durável, na transação da gravação do cadastro.
/// </summary>
public sealed class ConviteDeAceiteDoAssinante(
    IUnidadeReader unidades, IRegistroDePedidosDeEmail registro, IOptions<OpcoesDoConviteDeAssinante> opcoes)
{
    /// <summary>
    /// A unidade viva; nula se não existe ou foi excluída. Usa de propósito a leitura sem cache, para não errar com o
    /// dado velho do leitor com cache.
    /// </summary>
    public Task<UnidadeView?> UnidadeAtivaAsync(Guid unidadeId, CancellationToken cancellationToken) =>
        unidades.ObterPorIdSemCacheAsync(unidadeId, cancellationToken);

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
