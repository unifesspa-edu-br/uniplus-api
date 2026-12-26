namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Os dados de um documento do resultado como a origem os leu do banco, com os nomes ainda como estão gravados.</summary>
internal abstract class DadosDaOrigem
{
    /// <summary>
    /// O SHA-256 dos dados de que o documento depende, sem quem o assina. Inclui a versão atual do modelo da origem, para que um documento
    /// de modelo anterior não fique pronto.
    /// </summary>
    public abstract string ResumoSemAssinantes { get; }

    /// <summary>Os dados de nome a decifrar; vazia quando o documento não mostra nome.</summary>
    public abstract IReadOnlyList<NomeGravado> Nomes { get; }

    /// <summary>Os arquivos dos anexos, em cada formato, na ordem de publicação. Não usa o banco.</summary>
    /// <param name="nomes">O nome de exibição por inscrição, decifrado de <see cref="Nomes"/>.</param>
    /// <param name="assinantes">A lista gravada no pedido do documento.</param>
    /// <exception cref="ArgumentException">Falta um dado de que os arquivos dependem.</exception>
    /// <exception cref="InvalidOperationException">Falta o nome de quem o documento tem de mostrar pelo nome.</exception>
    public abstract IReadOnlyList<ArquivoAConverter> Montar(IReadOnlyDictionary<Guid, string> nomes, AssinantesDaEmissao assinantes);

    // Os dados são de pessoas e não podem sair em registro nem em mensagem.
    public sealed override string ToString() => nameof(DadosDaOrigem);
}
