namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

internal sealed partial class DadosDaListaDaChamada(
    IReadOnlyList<LinhaDaListaDaChamada> linhas, FormaDoNomePublico forma, IReadOnlyList<NomeGravado> nomes,
    ResultadoNoDocumento resultado, string localEData, Guid documentoId, ILogger logger) : DadosDaOrigem
{
    public override string ResumoSemAssinantes => ResumoDaListaDaChamada.Calcular(linhas, forma, Nomes, resultado);

    public override IReadOnlyList<NomeGravado> Nomes => forma is SemNome ? [] : nomes;

    internal static async Task<IReadOnlyList<NomeGravado>> LerNomesAsync(
        IReadOnlyList<LinhaDaListaDaChamada> linhas, FormaDoNomePublico forma, INomesDasInscricoes leitor, CancellationToken cancellationToken) =>
        forma is SemNome ? [] : await leitor.LerGravadosAsync([.. linhas.Select(static linha => linha.InscricaoId)], cancellationToken).ConfigureAwait(false);

    public override IReadOnlyList<ArquivoAConverter> Montar(IReadOnlyDictionary<Guid, string> nomes, AssinantesDaEmissao assinantes)
    {
        ArgumentNullException.ThrowIfNull(nomes);
        ArgumentNullException.ThrowIfNull(assinantes);
        ConferirNomes(nomes);
        AssinantesDoDocumento quemAssina = AssinantesNoDocumento.Do(localEData, assinantes);
        CursoNoAnexo<LinhaDaListaDaChamada>[] cursos = [.. linhas.GroupBy(static linha => linha.OfertaCursoOrigemId)
            .Select(static grupo => new CursoNoAnexo<LinhaDaListaDaChamada>(
                grupo.Key, grupo.First().Curso, [.. grupo.OrderBy(static linha => linha.NumeroDaInscricao, StringComparer.Ordinal)]))];
        TipoDeBanca[] tipos = TabelaDaListaDaChamada.Tipos(linhas);
        return [.. DivisaoDoAnexo.Dividir(cursos, DivisaoDoAnexo.LinhasDaClassificacaoPorArquivo)
            .Select(arquivo => Arquivo(arquivo, nomes, quemAssina, tipos)), Planilha(cursos, nomes, tipos)];
    }

    private void ConferirNomes(IReadOnlyDictionary<Guid, string> nomes)
    {
        if (forma is SemNome) return;
        int ausentes = linhas.Count(linha => !nomes.TryGetValue(linha.InscricaoId, out string? nome) || string.IsNullOrWhiteSpace(nome));
        if (ausentes == 0) return;
        LogInscricoesSemNome(logger, documentoId, ausentes);
        throw new InvalidOperationException("O nome é publicado e há inscrição da chamada sem ele.");
    }

    private ArquivoPdfAConverter Arquivo(ArquivoDoAnexo<LinhaDaListaDaChamada> arquivo,
        IReadOnlyDictionary<Guid, string> nomes, AssinantesDoDocumento assinantes, TipoDeBanca[] tipos) => new(
        AnexoDoResultado.ResultadoDaHabilitacao, arquivo.Numero, arquivo.Total, IdentificacaoDoArquivoDoAnexo.Da(arquivo, resultado).NomeDoArquivo,
        [.. arquivo.Partes.SelectMany(static parte => parte.Curso.Linhas).Select(static linha => linha.InscricaoId).Distinct()],
        () => TabelaDaListaDaChamada.Montar(arquivo, resultado, forma, nomes, assinantes, tipos));

    private ArquivoDePlanilhaAConverter Planilha(IReadOnlyList<CursoNoAnexo<LinhaDaListaDaChamada>> cursos,
        IReadOnlyDictionary<Guid, string> nomes, TipoDeBanca[] tipos) => new(
        AnexoDoResultado.ResultadoDaHabilitacao, IdentificacaoDoArquivoDoAnexo.DaPlanilhaDaHabilitacao(resultado).NomeDoArquivo,
        [.. linhas.Select(static linha => linha.InscricaoId).Distinct()], TabelaDaListaDaChamada.Planilha(cursos, resultado, forma, nomes, tipos));

    [LoggerMessage(Level = LogLevel.Error, Message = "O documento do resultado {DocumentoId} não foi montado: o nome é publicado e {Quantidade} inscrição(ões) da chamada não o têm.")]
    private static partial void LogInscricoesSemNome(ILogger logger, Guid documentoId, int quantidade);
}
