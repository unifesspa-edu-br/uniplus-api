namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Decifra os links das salas de uma sessão, sempre depois de registrar o acesso a ela: para quem os consulta e para a gravação que os
/// compara com os informados.
/// </summary>
public sealed class AberturaDosLinksDaSessao(IAgendaDasBancasRepository agenda, IVerificadorDeAcesso verificador, ICifradorDeLinkDaSala cifrador)
{
    internal async Task<Result<LinksDaSessaoDto>> AbrirAsync(AcessoAAgendaDasBancas acesso, Guid sessaoId, CancellationToken cancellationToken)
    {
        LinksCifradosDaSessao? links = await agenda.ObterLinksAsync(sessaoId, acesso.Ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        if (links is null)
        {
            return Result<LinksDaSessaoDto>.Failure(SessaoDaBancaErrors.NaoEncontrada());
        }

        LinksAbertos abertos = await RegistrarEDecifrarAsync(acesso, sessaoId, links, cancellationToken).ConfigureAwait(false);
        return Result<LinksDaSessaoDto>.Success(new(abertos.Entrevista?.ParaTexto(), abertos.Discussao?.ParaTexto()));
    }

    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro do acesso não foi gravado; nada é decifrado.</exception>
    internal async Task<LinksAbertos> RegistrarEDecifrarAsync(
        AcessoAAgendaDasBancas acesso, Guid sessaoId, LinksCifradosDaSessao links, CancellationToken cancellationToken)
    {
        await verificador.RegistrarParaCadaAsync(acesso.Decisao, ResourceTiposSelecao.SessaoDaBanca, [sessaoId], cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return new(await DecifrarAsync(links.Entrevista, cancellationToken).ConfigureAwait(false),
            await DecifrarAsync(links.Discussao, cancellationToken).ConfigureAwait(false));
    }

    private async Task<LinkDaSala?> DecifrarAsync(LinkDaSalaCifrado? link, CancellationToken cancellationToken) =>
        link is null ? null : await cifrador.DecifrarAsync(link, cancellationToken).ConfigureAwait(false);
}
