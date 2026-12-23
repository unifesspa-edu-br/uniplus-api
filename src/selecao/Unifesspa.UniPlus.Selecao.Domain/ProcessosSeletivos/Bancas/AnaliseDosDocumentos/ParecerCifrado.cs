namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O parecer pronto para gravar. Os identificadores dos registros vêm escolhidos porque cada conteúdo cifrado leva o do seu.
/// </summary>
/// <param name="Id">O identificador do parecer.</param>
/// <param name="Conteudo">O <see cref="ConteudoDoParecer"/> cifrado.</param>
/// <param name="Itens">Uma decisão por documento do cadastro.</param>
/// <param name="Marcacoes">O <see cref="ConteudoDasMarcacoes"/> cifrado.</param>
public sealed record ParecerCifrado(
    Guid Id, ConteudoCifradoDoParecer Conteudo, IReadOnlyList<ItemCifradoDoParecer> Itens, ConteudoCifradoDasMarcacoes Marcacoes);

/// <summary>A decisão cifrada sobre um documento.</summary>
/// <param name="Id">O identificador do registro da decisão.</param>
/// <param name="ItemId">O documento decidido (<see cref="ItemDaAnalise.ItemId"/>).</param>
/// <param name="ComprovanteId">O comprovante do envio analisado.</param>
/// <param name="Conteudo">O <see cref="ConteudoDoItemDoParecer"/> cifrado.</param>
public sealed record ItemCifradoDoParecer(Guid Id, Guid ItemId, Guid ComprovanteId, ConteudoCifradoDoParecer Conteudo);
