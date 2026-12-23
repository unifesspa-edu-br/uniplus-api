namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Diz quais documentos do processo quem publica pode usar no ato. O arquivo enviado para uma fase só serve ao ato dela. O
/// arquivo da unidade dona do processo serve ao ato avulso e, no ato de uma fase, só a quem também tem a permissão de
/// publicar o processo na unidade dona.
/// </summary>
/// <remarks>
/// A permissão na unidade dona só é decidida quando o pedido cita arquivo dela: quem publica o arquivo da própria fase não
/// gera uma negativa no registro de acessos.
/// </remarks>
public sealed class DocumentosUtilizaveisNoAto(IVerificadorDeAcesso verificador, IUnidadeDonaDoProcesso donos)
{
    /// <param name="processoId">O processo do ato.</param>
    /// <param name="faseDoAto">A fase do ato; nula no ato avulso, que é da unidade dona.</param>
    /// <param name="documentos">Os documentos do processo que o pedido cita.</param>
    /// <param name="cancellationToken">Cancela a decisão.</param>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal async Task<IReadOnlyList<DocumentoAPublicar>> SelecionarAsync(
        Guid processoId, Guid? faseDoAto, IReadOnlyList<DocumentoAPublicar> documentos, CancellationToken cancellationToken)
    {
        bool aceitaOsDaDona = faseDoAto is null
            || (documentos.Any(static d => d.FaseId is null) && await PublicaNaUnidadeDonaAsync(processoId, cancellationToken).ConfigureAwait(false));

        return [.. documentos.Where(d => d.FaseId is { } fase ? fase == faseDoAto : aceitaOsDaDona)];
    }

    private async Task<bool> PublicaNaUnidadeDonaAsync(Guid processoId, CancellationToken cancellationToken) =>
        await AcessoAoProcesso.VerificarAsync(
            verificador, donos, processoId, PermissaoSelecao.ProcessosPublicar,
            unidade => AcessoAoProcesso.ResourceDoProcesso(unidade, processoId), cancellationToken).ConfigureAwait(false) == ResultadoDoAcesso.Permitido;
}
