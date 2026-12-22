namespace Unifesspa.UniPlus.Selecao.Domain.Leiautes;

using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// O arquivo que o INEP devolve: texto UTF-8 separado por <c>;</c>, sem cabeçalho, lido pela
/// posição da coluna. Aceita fim de linha <c>\n</c> ou <c>\r\n</c> e uma marca BOM no início.
/// </summary>
public sealed class LeiauteDeRetornoDoInep : ILeiauteDeArquivoDoInep
{
    public const char Separador = ';';

    private LeiauteDeRetornoDoInep(
        string codigo, string versao, string descricao, bool ativo, IReadOnlyList<ColunaDoRetorno> colunas, int primeiraEdicaoAtendida, int? ultimaEdicaoAtendida)
    {
        Codigo = codigo;
        Versao = versao;
        Descricao = descricao;
        Ativo = ativo;
        PrimeiraEdicaoAtendida = primeiraEdicaoAtendida;
        UltimaEdicaoAtendida = ultimaEdicaoAtendida;
        Colunas = colunas;
        QuantidadeDeCampos = colunas.Count;
        Hash = DefinicaoCanonicaDoLeiaute.Hash(
            codigo, versao, Tipo, Separador.ToString(), "LF|CRLF", QuantidadeDeCampos, colunas);
    }

    public string Codigo { get; }

    public string Versao { get; }

    public TipoDeLeiauteDoInep Tipo => TipoDeLeiauteDoInep.Retorno;

    public string Descricao { get; }

    public bool Ativo { get; }

    public string Hash { get; }

    public int QuantidadeDeCampos { get; }

    public int PrimeiraEdicaoAtendida { get; }

    public int? UltimaEdicaoAtendida { get; }

    public IReadOnlyList<ColunaDoRetorno> Colunas { get; }

    /// <summary>
    /// Monta o leiaute conferindo a definição: posições contíguas desde zero, uma coluna de CPF, uma
    /// de nome, uma de número de inscrição e a nota e a situação de cada uma das cinco áreas, cada uma uma só vez.
    /// A coluna de sexo é opcional, porque há formato do INEP que não a traz, e não pode se repetir.
    /// Uma definição incoerente é erro de programação do catálogo, não de quem importa o arquivo.
    /// </summary>
    public static LeiauteDeRetornoDoInep Criar(
        string codigo, string versao, string descricao, bool ativo, IReadOnlyList<ColunaDoRetorno> colunas, int primeiraEdicaoAtendida, int? ultimaEdicaoAtendida)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(versao);
        ArgumentException.ThrowIfNullOrWhiteSpace(descricao);
        ArgumentNullException.ThrowIfNull(colunas);
        ArgumentOutOfRangeException.ThrowIfLessThan(primeiraEdicaoAtendida, 1);
        if (ultimaEdicaoAtendida < primeiraEdicaoAtendida)
        {
            throw new ArgumentOutOfRangeException(nameof(ultimaEdicaoAtendida));
        }

        ColunaDoRetorno[] ordenadas = [.. colunas.OrderBy(static c => c.Posicao)];
        ConferirColunas(ordenadas);
        return new LeiauteDeRetornoDoInep(codigo, versao, descricao, ativo, ordenadas, primeiraEdicaoAtendida, ultimaEdicaoAtendida);
    }

    private static void ConferirColunas(ColunaDoRetorno[] colunas)
    {
        if (colunas.Where((coluna, indice) => coluna.Posicao != indice).Any())
        {
            throw new ArgumentException("As posições das colunas devem ser contíguas a partir de zero.", nameof(colunas));
        }

        ConferirCampoUnico(colunas, CampoDoRetorno.Cpf, area: null);
        ConferirCampoUnico(colunas, CampoDoRetorno.NumeroDeInscricaoNoEnem, area: null);
        ConferirCampoUnico(colunas, CampoDoRetorno.Nome, area: null);
        ConferirCampoOpcional(colunas, CampoDoRetorno.Sexo);
        foreach (string area in AreaDoEnem.Todas)
        {
            ConferirCampoUnico(colunas, CampoDoRetorno.Nota, area);
            ConferirCampoUnico(colunas, CampoDoRetorno.Situacao, area);
        }
    }

    public LeiauteDeRetornoDoInep ComAtivo(bool ativo) => new(Codigo, Versao, Descricao, ativo, Colunas, PrimeiraEdicaoAtendida, UltimaEdicaoAtendida);

    private static void ConferirCampoOpcional(ColunaDoRetorno[] colunas, CampoDoRetorno campo)
    {
        if (colunas.Count(c => c.Campo == campo) > 1)
        {
            throw new ArgumentException($"O leiaute deve ter no máximo uma coluna para {campo}.", nameof(colunas));
        }
    }

    private static void ConferirCampoUnico(ColunaDoRetorno[] colunas, CampoDoRetorno campo, string? area)
    {
        if (colunas.Count(c => c.Campo == campo && c.Area == area) != 1)
        {
            throw new ArgumentException($"O leiaute deve ter exatamente uma coluna para {campo}{(area is null ? string.Empty : $" ({area})")}.", nameof(colunas));
        }
    }
}
