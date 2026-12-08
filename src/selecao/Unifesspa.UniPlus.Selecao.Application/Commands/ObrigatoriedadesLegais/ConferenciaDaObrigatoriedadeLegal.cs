namespace Unifesspa.UniPlus.Selecao.Application.Commands.ObrigatoriedadesLegais;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Confere os campos e as referências do pedido de obrigatoriedade legal.</summary>
public sealed class ConferenciaDaObrigatoriedadeLegal(
    ITipoProcessoReader tipoProcessoReader,
    ReferenciasDoPredicado referenciasDoPredicado)
{
    /// <summary>Devolve as recusas dos campos e depois das referências.</summary>
    public async Task<IReadOnlyList<FieldError>> ConferirAsync(IObrigatoriedadeLegalDoComando conteudo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        List<FieldError> recusas = [.. ObrigatoriedadeLegal.ValidarCampos(
            conteudo.TipoProcessoCodigo, CodigoLidoDoPedido.Ler<CategoriaObrigatoriedade>(conteudo.Categoria),
            conteudo.RegraCodigo, conteudo.Predicado, conteudo.ComoTextoNormativo(), conteudo.VigenciaInicio, conteudo.VigenciaFim).Errors];
        if (CampoAceito(recusas, "tipoProcessoCodigo") && !await TipoDeProcessoServeAsync(conteudo.TipoProcessoCodigo!, cancellationToken).ConfigureAwait(false))
        {
            recusas.Add(new FieldError("tipoProcessoCodigo", RecusasDaObrigatoriedadeLegal.TipoProcessoNaoEncontradoOuInativo()));
        }

        recusas.AddRange(await referenciasDoPredicado.ConferirAsync(conteudo.Predicado, recusas, cancellationToken).ConfigureAwait(false));
        return recusas;
    }

    internal static bool CampoAceito(IReadOnlyList<FieldError> recusas, string campo) =>
        recusas.All(r => !string.Equals(r.Field, campo, StringComparison.Ordinal));

    private async Task<bool> TipoDeProcessoServeAsync(string codigo, CancellationToken cancellationToken) =>
        string.Equals(codigo, TodosOsTiposDeProcesso.Codigo, StringComparison.Ordinal)
        || await tipoProcessoReader.ObterAtivoPorCodigoAsync(codigo, cancellationToken).ConfigureAwait(false) is not null;
}
