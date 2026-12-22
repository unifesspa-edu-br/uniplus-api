namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a banca escreve no parecer sobre a classificação: o motivo e, só no desfavorável, os itens do edital e o texto complementar.</summary>
public sealed class ConteudoDoParecerDaClassificacao
{
    public ConteudoDoParecerDaClassificacao(Guid motivoId, ItensDoEditalDescumpridos itensDescumpridos, TextoSensivelCifrado? textoComplementar)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(motivoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(itensDescumpridos);
        (MotivoId, ItensDescumpridos, TextoComplementar) = (motivoId, itensDescumpridos, textoComplementar);
    }

    public Guid MotivoId { get; }
    public ItensDoEditalDescumpridos ItensDescumpridos { get; }
    public TextoSensivelCifrado? TextoComplementar { get; }

    internal bool TemTextoOuItens => TextoComplementar is not null || ItensDescumpridos.Itens.Count > 0;
}
