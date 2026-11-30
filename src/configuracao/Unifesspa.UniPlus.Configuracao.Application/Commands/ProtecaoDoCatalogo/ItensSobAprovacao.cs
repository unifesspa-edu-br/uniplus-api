namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Carrega, rastreado para mutação, o tipo de documento ou o dado sob o circuito de aprovação. O item inexistente ou
/// removido responde o não encontrado do próprio cadastro.
/// </summary>
public sealed class ItensSobAprovacao
{
    private static readonly DomainError TipoNaoEncontrado = new(TipoDocumentoErrorCodes.NaoEncontrado, "Tipo de documento não encontrado.");
    private static readonly DomainError DadoNaoEncontrado = new(DadoCandidatoErrorCodes.NaoEncontrado, "Dado do candidato não encontrado.");

    private readonly ITipoDocumentoRepository _tipos;
    private readonly IDadoCandidatoRepository _dados;

    public ItensSobAprovacao(ITipoDocumentoRepository tipos, IDadoCandidatoRepository dados)
    {
        ArgumentNullException.ThrowIfNull(tipos);
        ArgumentNullException.ThrowIfNull(dados);

        _tipos = tipos;
        _dados = dados;
    }

    internal async Task<Result<IItemSobAprovacao>> ObterAsync(ItemDaProtecao item, CancellationToken cancellationToken)
    {
        if (item.Cadastro == CadastroDoCatalogo.Dado)
        {
            DadoCandidato? dado = await _dados.ObterPorIdAsync(item.ItemId, cancellationToken).ConfigureAwait(false);
            return dado is null ? Result<IItemSobAprovacao>.Failure(DadoNaoEncontrado) : Result<IItemSobAprovacao>.Success(new DadoSobAprovacao(dado));
        }

        TipoDocumento? tipo = await _tipos.ObterPorIdAsync(item.ItemId, cancellationToken).ConfigureAwait(false);
        return tipo is null ? Result<IItemSobAprovacao>.Failure(TipoNaoEncontrado) : Result<IItemSobAprovacao>.Success(new TipoSobAprovacao(tipo));
    }
}
