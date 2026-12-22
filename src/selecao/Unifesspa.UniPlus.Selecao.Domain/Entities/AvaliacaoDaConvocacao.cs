namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>A avaliação que a banca faz de uma convocação que recebeu; cada encaminhamento tem uma só.</summary>
public sealed class AvaliacaoDaConvocacao : IIdentificavel
{
    public Guid Id { get; private init; }
    public Guid EncaminhamentoId { get; private init; }

    private AvaliacaoDaConvocacao() { }

    public static AvaliacaoDaConvocacao Do(EncaminhamentoDaConvocacao encaminhamento)
    {
        ArgumentNullException.ThrowIfNull(encaminhamento);
        return new() { Id = Guid.CreateVersion7(), EncaminhamentoId = encaminhamento.Id };
    }
}
