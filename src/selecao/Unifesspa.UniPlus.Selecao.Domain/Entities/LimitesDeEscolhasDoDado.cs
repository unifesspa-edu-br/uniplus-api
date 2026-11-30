namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

/// <summary>Quantidades de escolhas declaradas para um dado do processo.</summary>
public sealed class LimitesDeEscolhasDoDado : EntityBase, IParteDoProcesso
{
    public Guid ProcessoSeletivoId { get; private set; }

    public string CodigoDoDado { get; private set; } = string.Empty;

    public int? QuantidadeMinimaDeEscolhas { get; private set; }

    public int? QuantidadeMaximaDeEscolhas { get; private set; }

    private LimitesDeEscolhasDoDado() { }

    public static LimitesDeEscolhasDoDado Criar(string codigoDoDado, int? quantidadeMinimaDeEscolhas, int? quantidadeMaximaDeEscolhas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoDoDado);
        return new LimitesDeEscolhasDoDado
        {
            CodigoDoDado = codigoDoDado,
            QuantidadeMinimaDeEscolhas = quantidadeMinimaDeEscolhas,
            QuantidadeMaximaDeEscolhas = quantidadeMaximaDeEscolhas,
        };
    }

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;
}
