namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Registra o pedido, já conferido, de geração do documento do resultado. Quando o documento que vale na lista já saiu dos mesmos dados,
/// devolve-o; senão, encerra-o e pede outro.
/// </summary>
/// <remarks>
/// Não autoriza: quem chama decide a permissão antes. Trava primeiro a origem e depois o documento, a mesma ordem do fim da geração, e exige
/// transação aberta.
/// </remarks>
public sealed class RegistroDoPedidoDoDocumento(
    OrigensDoDocumento origens, IDocumentosDoResultadoRepository documentos, IUnitOfWork unidade, TimeProvider relogio,
    IOptions<GeracaoDoDocumentoDoResultadoOptions> opcoes)
{
    /// <param name="usuario">Quem pede o documento.</param>
    /// <returns>O documento, com a mensagem que inicia a geração quando ele é novo, ou o que mudou desde a conferência e impede gerá-lo.</returns>
    internal async Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> RegistrarAsync(
        PedidoConferido pedido, IUserContext usuario, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(usuario);
        IOrigemDoDocumento origem = origens.Da(pedido.Origem);
        await origem.TravarPedidoAsync(pedido.ProcessoId, cancellationToken).ConfigureAwait(false);
        AutoriaDoRegistro autoria = new(usuario.UserId!, usuario.NomeCompleto, relogio.GetUtcNow().TruncadoEmMicrossegundos());
        Result<AssinantesDaEmissao> assinantes = await origem
            .ReconferirAsync(pedido, autoria.RegistradoEm, cancellationToken).ConfigureAwait(false);
        return assinantes.IsFailure
            ? (Result<Guid>.ValidationFailure(assinantes.Errors), [])
            : await ReaproveitarOuCriarAsync(pedido, autoria, assinantes.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> ReaproveitarOuCriarAsync(
        PedidoConferido pedido, AutoriaDoRegistro autoria, AssinantesDaEmissao assinantes, CancellationToken cancellationToken)
    {
        string resumo = ResumoDoDocumento.ComAssinantes(pedido.ResumoSemAssinantes, assinantes.Aptos);
        DocumentoDoResultado? vigente = await documentos
            .ObterVigenteDaListaParaAlteracaoAsync(pedido.Origem, pedido.Item, cancellationToken).ConfigureAwait(false);
        if (vigente?.Atende(pedido.Origem, resumo, autoria.RegistradoEm) == true)
            return (Result<Guid>.Success(vigente.Id), []);
        await EncerrarAsync(vigente, autoria.RegistradoEm, cancellationToken).ConfigureAwait(false);
        return await CriarAsync(DocumentoDoResultado.Pedir(pedido.Item, pedido.Origem, pedido.VersaoConfiguracaoId, resumo, autoria,
            autoria.RegistradoEm + opcoes.Value.PrazoMaximo, assinantes), cancellationToken).ConfigureAwait(false);
    }

    // Gravado antes do documento novo, porque o banco não aceita dois que valham na mesma lista.
    private async Task EncerrarAsync(DocumentoDoResultado? vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (vigente?.EncerrarPorNovaEmissao(instante) == true)
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> CriarAsync(
        DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        documentos.Adicionar(documento);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return (Result<Guid>.Success(documento.Id), [new GerarDocumentoDoResultado(documento.Id)]);
    }
}
