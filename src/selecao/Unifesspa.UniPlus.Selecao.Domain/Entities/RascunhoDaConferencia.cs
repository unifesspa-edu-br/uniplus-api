namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Kernel.Domain.Entities;

using ValueObjects;

/// <summary>
/// As marcações salvas de quem está com um cadastro, antes do registro final. Uma por atribuição: quem recebe o cadastro por redistribuição
/// começa sem nada, e o rascunho anterior fica guardado sem aparecer. O registro final apaga os rascunhos do cadastro.
/// </summary>
public sealed class RascunhoDaConferencia : EntityBase
{
    public Guid AvaliacaoId { get; private init; }
    public Guid AtribuicaoId { get; private init; }
    public ConteudoCifradoDaConferencia Conteudo { get; private set; } = null!;
    public DateTimeOffset GravadoEm { get; private set; }

    private RascunhoDaConferencia() { }

    /// <param name="id">Escolhido por quem cifra o conteúdo, que o leva dentro dele.</param>
    public static RascunhoDaConferencia Criar(
        Guid id, AvaliacaoDaConvocacao avaliacao, ConteudoCifradoDaConferencia conteudo, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(conteudo);
        RascunhoDaConferencia rascunho = new()
        {
            Id = id,
            AvaliacaoId = avaliacao.Id,
            AtribuicaoId = avaliacao.AtribuicaoVigenteId
                ?? throw new InvalidOperationException("Só quem está com o cadastro salva marcações dele."),
        };
        rascunho.Regravar(conteudo, instante);
        return rascunho;
    }

    public void Regravar(ConteudoCifradoDaConferencia conteudo, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        Conteudo = conteudo;
        GravadoEm = instante.ToUniversalTime();
    }
}
