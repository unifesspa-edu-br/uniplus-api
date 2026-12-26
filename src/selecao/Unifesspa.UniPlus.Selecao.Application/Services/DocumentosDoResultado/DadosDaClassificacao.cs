namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Os dados do documento de um cálculo da classificação, divididos nos arquivos dos dois anexos do resultado.</summary>
/// <param name="localEData">O município e o dia do pedido, que aparecem junto dos assinantes.</param>
internal sealed partial class DadosDaClassificacao(DadosLidosDoDocumento lidos, string localEData, Guid documentoId, ILogger logger) : DadosDaOrigem
{
    public override string ResumoSemAssinantes => lidos.ResumoSemAssinantes;

    public override IReadOnlyList<NomeGravado> Nomes => lidos.Nomes;

    /// <exception cref="ArgumentException">O cálculo não chegou ao fim, ou falta o dado de um curso, uma pessoa, uma modalidade ou uma regra dele.</exception>
    public override IReadOnlyList<ArquivoAConverter> Montar(IReadOnlyDictionary<Guid, string> nomes, AssinantesDaEmissao assinantes)
    {
        ArgumentNullException.ThrowIfNull(nomes);
        ArgumentNullException.ThrowIfNull(assinantes);
        DadosDoDocumentoDoResultado dados = lidos.Dados.FormaDoNome is SemNome ? lidos.Dados : ComOsNomes(nomes);
        AssinantesDoDocumento quemAssina = AssinantesNoDocumento.Do(localEData, assinantes);
        ConteudoDoDocumentoDoResultado conteudo = ConteudoDoDocumentoDoResultado.Montar(dados);
        return
        [
            .. DivisaoDoAnexo.Dividir(conteudo.Classificacao, DivisaoDoAnexo.LinhasDaClassificacaoPorArquivo)
                .Select(arquivo => DaClassificacao(arquivo, quemAssina)),
            .. DivisaoDoAnexo.Dividir(conteudo.ListaDeEspera, DivisaoDoAnexo.LinhasDaListaDeEsperaPorArquivo)
                .Select(arquivo => DaListaDeEspera(arquivo, quemAssina)),
        ];
    }

    private DadosDoDocumentoDoResultado ComOsNomes(IReadOnlyDictionary<Guid, string> nomes)
    {
        InscricaoNoDocumento[] inscricoes = [.. lidos.Dados.Inscricoes
            .Select(inscricao => inscricao with { NomeDeExibicao = nomes.GetValueOrDefault(inscricao.InscricaoId) })];
        int semNome = inscricoes.Count(static inscricao => string.IsNullOrWhiteSpace(inscricao.NomeDeExibicao));
        if (semNome == 0)
            return lidos.Dados with { Inscricoes = inscricoes };
        LogInscricoesSemNome(logger, documentoId, semNome);
        throw new InvalidOperationException("O nome é publicado e há inscrição do cálculo sem ele.");
    }

    private ArquivoPdfAConverter DaClassificacao(ArquivoDoAnexo<LinhaDaClassificacao> arquivo, AssinantesDoDocumento assinantes) => new(
        AnexoDoResultado.Classificacao, arquivo.Numero, arquivo.Total, IdentificacaoDoArquivoDoAnexo.Da(arquivo, lidos.Resultado).NomeDoArquivo,
        Inscricoes(arquivo, static linha => linha.Pessoa),
        () => TabelasDoResultado.Da(arquivo, lidos.Resultado, lidos.Dados.FormaDoNome, lidos.CasasDaNota, assinantes));

    private ArquivoPdfAConverter DaListaDeEspera(ArquivoDoAnexo<LinhaDaListaDeEspera> arquivo, AssinantesDoDocumento assinantes) => new(
        AnexoDoResultado.ListaDeEspera, arquivo.Numero, arquivo.Total, IdentificacaoDoArquivoDoAnexo.Da(arquivo, lidos.Resultado).NomeDoArquivo,
        Inscricoes(arquivo, static linha => linha.Pessoa),
        () => TabelasDoResultado.Da(arquivo, lidos.Resultado, lidos.Dados.FormaDoNome, assinantes));

    // As linhas só têm o número da inscrição. A busca é por conjunto porque a mensagem de erro de um dicionário mostraria o número.
    private Guid[] Inscricoes<TLinha>(ArquivoDoAnexo<TLinha> arquivo, Func<TLinha, IdentificacaoPublica> pessoa)
    {
        HashSet<string> numeros = arquivo.Partes.SelectMany(static parte => parte.Curso.Linhas).Select(linha => pessoa(linha).NumeroInscricao)
            .ToHashSet(StringComparer.Ordinal);
        return [.. lidos.Dados.Inscricoes.Where(inscricao => numeros.Contains(inscricao.NumeroInscricao)).Select(static inscricao => inscricao.InscricaoId)];
    }

    [LoggerMessage(Level = LogLevel.Error,
        Message = "O documento do resultado {DocumentoId} não foi montado: o nome é publicado e {Quantidade} inscrição(ões) do cálculo não o têm.")]
    private static partial void LogInscricoesSemNome(ILogger logger, Guid documentoId, int quantidade);
}
