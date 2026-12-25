namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Contracts;

using Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O ato de convocação lido como qualquer ato do processo; ele nunca corrige outro.</summary>
internal sealed class DadosDoAtoDaChamada(PedidoDoAtoDaChamada pedido) : IDadosDoAtoPublicado
{
    public Guid ProcessoSeletivoId => pedido.ProcessoSeletivoId;

    public string? Numero => pedido.Numero;

    public DateOnly? DataDoAto => pedido.DataDoAto;

    public string? Assinante => pedido.Assinante;

    public Guid? DocumentoPrincipalId => pedido.DocumentoPrincipalId;

    public IReadOnlyList<AnexoSolicitadoDoAto> Anexos { get; } =
        [.. pedido.Anexos.Select(static anexo => new AnexoSolicitadoDoAto(anexo.DocumentoId, anexo.Nome))];

    public Guid? AtoCorrigidoId => null;

    public string? MotivoDaCorrecao => null;

    /// <summary>
    /// Os valores que o registro do ato não guarda. Os outros pedidos de publicação passam por eles antes de chegar ao
    /// comando; o da chamada chega por outro módulo.
    /// </summary>
    public IReadOnlyList<FieldError> RecusasDaForma() => [.. NumeroAcimaDoLimite(), .. DataInvalida(), .. AssinanteAcimaDoLimite()];

    private IEnumerable<FieldError> NumeroAcimaDoLimite()
    {
        if (Numero?.Length > AtoDoProcesso.NumeroMaxLength)
        {
            yield return new("numero", new DomainError(CodigosDeValidacao.Tamanho, MensagensDosDadosDoAto.NumeroAcimaDoLimite));
        }
    }

    private IEnumerable<FieldError> DataInvalida()
    {
        if (DataDoAto == default(DateOnly))
        {
            yield return new(AusenciasNosDadosDoAto.CampoDaData, new DomainError(CodigosDeValidacao.Regra, MensagensDosDadosDoAto.DataInvalida));
        }
    }

    private IEnumerable<FieldError> AssinanteAcimaDoLimite()
    {
        if (!string.IsNullOrWhiteSpace(Assinante) && Assinante.Length > AtoDoProcesso.AssinanteMaxLength)
        {
            yield return new(
                AusenciasNosDadosDoAto.CampoDoAssinante, new DomainError(CodigosDeValidacao.Tamanho, MensagensDosDadosDoAto.AssinanteAcimaDoLimite));
        }
    }
}
