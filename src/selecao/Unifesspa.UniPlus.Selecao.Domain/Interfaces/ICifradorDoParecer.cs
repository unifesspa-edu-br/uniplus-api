namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Cifra e decifra o conteúdo do parecer e da devolução. O tamanho do conteúdo cifrado cresce em blocos, para não revelar o tamanho do
/// texto. Decifrar falha quando o conteúdo é de outro registro.
/// </summary>
public interface ICifradorDoParecer
{
    Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoParecer conteudo, CancellationToken cancellationToken);
    Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoItemDoParecer conteudo, CancellationToken cancellationToken);
    Task<ConteudoCifradoDasMarcacoes> CifrarAsync(ConteudoDasMarcacoes conteudo, CancellationToken cancellationToken);
    Task<TextoSensivelCifrado> CifrarAsync(ConteudoDaDevolucao conteudo, CancellationToken cancellationToken);

    Task<ConteudoDoParecer> DecifrarParecerAsync(Guid parecerId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken);
    Task<ConteudoDoItemDoParecer> DecifrarItemAsync(Guid itemDoParecerId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken);
    Task<ConteudoDasMarcacoes> DecifrarMarcacoesAsync(Guid registroId, ConteudoCifradoDasMarcacoes cifrado, CancellationToken cancellationToken);
    Task<ConteudoDaDevolucao> DecifrarDevolucaoAsync(Guid devolucaoId, TextoSensivelCifrado cifrada, CancellationToken cancellationToken);
}
