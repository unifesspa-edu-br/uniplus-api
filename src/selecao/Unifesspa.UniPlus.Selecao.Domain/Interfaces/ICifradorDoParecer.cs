namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Cifra e decifra o conteúdo do parecer, da devolução, do voto e da votação. Decifrar falha quando o conteúdo é de outro registro.
/// </summary>
public interface ICifradorDoParecer
{
    Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoParecer conteudo, CancellationToken cancellationToken);
    Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoItemDoParecer conteudo, CancellationToken cancellationToken);
    Task<ConteudoCifradoDasMarcacoes> CifrarAsync(ConteudoDasMarcacoes conteudo, CancellationToken cancellationToken);
    Task<TextoSensivelCifrado> CifrarAsync(ConteudoDaDevolucao conteudo, CancellationToken cancellationToken);
    Task<ConteudoCifradoDaConferencia> CifrarAsync(ConteudoDoRascunho conteudo, CancellationToken cancellationToken);
    Task<ConteudoDoRascunho> DecifrarRascunhoAsync(Guid rascunhoId, ConteudoCifradoDaConferencia cifrado, CancellationToken cancellationToken);

    /// <summary>O parecer inteiro, com os documentos cifrados em paralelo. A falha de uma cifra falha o parecer todo.</summary>
    Task<ParecerCifrado> CifrarAsync(ParecerEmClaro parecer, CancellationToken cancellationToken);

    /// <summary>O voto inteiro cifrado, o conteúdo e as marcações. A falha de uma cifra falha o voto todo.</summary>
    Task<VotoPreparado> CifrarAsync(VotoEmClaro voto, CancellationToken cancellationToken);

    /// <summary>O resultado da votação encerrada, com o mesmo tamanho haja maioria ou não.</summary>
    Task<TextoSensivelCifrado> CifrarAsync(ConteudoDaVotacao conteudo, CancellationToken cancellationToken);

    Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoItemDoPedido conteudo, CancellationToken cancellationToken);

    /// <summary>Cifra, de cada documento lido, a quantidade e o SHA-256 do conjunto de arquivos; a ordem da entrada é mantida.</summary>
    Task<IReadOnlyList<DocumentoCifradoDaPreAnalise>> CifrarAsync(
        IReadOnlyList<DocumentoLidoNaPreAnalise> documentos, CancellationToken cancellationToken);

    /// <summary>O resumo do que há num item pedido, que só se compara com outro do mesmo item.</summary>
    Task<byte[]> ResumirAsync(Guid itemDoPedidoId, string? conteudo, CancellationToken cancellationToken);

    Task<ConteudoCifradoDoParecer> CifrarAsync(ConteudoDoParecerPreliminar conteudo, CancellationToken cancellationToken);

    Task<ConteudoDoItemDoPedido> DecifrarItemDoPedidoAsync(
        Guid itemDoPedidoId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken);

    Task<ConteudoDoParecerPreliminar> DecifrarParecerPreliminarAsync(
        Guid conclusaoId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken);

    /// <summary>O parecer gravado inteiro, com os documentos decifrados em paralelo.</summary>
    Task<ParecerEmClaro> DecifrarAsync(ParecerDaBanca parecer, CancellationToken cancellationToken);

    /// <summary>
    /// As decisões de vários pareceres gravados, um por parecer e na mesma ordem, sem decifrar as respostas da lista de conferência. A
    /// falha de uma decifra falha todas.
    /// </summary>
    Task<IReadOnlyList<DecisoesDoParecer>> DecifrarDecisoesAsync(IReadOnlyList<ParecerDaBanca> pareceres, CancellationToken cancellationToken);

    Task<ConteudoDoParecer> DecifrarParecerAsync(Guid parecerId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken);
    Task<ConteudoDoItemDoParecer> DecifrarItemAsync(Guid itemDoParecerId, ConteudoCifradoDoParecer cifrado, CancellationToken cancellationToken);
    Task<ConteudoDasMarcacoes> DecifrarMarcacoesAsync(Guid registroId, ConteudoCifradoDasMarcacoes cifrado, CancellationToken cancellationToken);
    Task<ConteudoDoVoto> DecifrarVotoAsync(Guid votoId, TextoSensivelCifrado cifrado, CancellationToken cancellationToken);
    Task<ConteudoDaVotacao> DecifrarVotacaoAsync(Guid votacaoId, TextoSensivelCifrado cifrado, CancellationToken cancellationToken);
    Task<ConteudoDaDevolucao> DecifrarDevolucaoAsync(Guid devolucaoId, TextoSensivelCifrado cifrada, CancellationToken cancellationToken);
}
