namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Uma inscrição como na lista da banca, com as edições do ENEM de cada curso e o texto complementar do parecer, seja qual for a banca
/// que o deu.
/// </summary>
/// <param name="TextoComplementar">Ausente quando o parecer não tem texto ou a inscrição não tem parecer.</param>
public sealed record ParecerRelidoDto(
    Guid InscricaoId,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumeroInscricao,
    CodigoComRotulo<SentidoDoMotivo> Sentido,
    string? GrupoDeCausas,
    IReadOnlyList<CausaDaEliminacaoDto> Causas,
    IReadOnlyList<CursoDaInscricaoAvaliadaDto> Cursos,
    ParecerDaInscricaoAvaliadaDto? Parecer,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Sensivel, Fonte = "selecao.pareceres_da_classificacao.texto_complementar_cifrado")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TextoComplementar)
{
    /// <summary>O nome social, quando a pessoa o preferiu. Não vem quando alguma versão publicada do processo não permite mostrá-lo.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Identificador)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    internal static ParecerRelidoDto De(InscricaoComParecerDto inscricao, string? textoComplementar) => new(
        inscricao.InscricaoId, inscricao.NumeroInscricao, inscricao.Sentido, inscricao.GrupoDeCausas, inscricao.Causas, inscricao.Cursos,
        inscricao.Parecer, textoComplementar)
    { Nome = inscricao.Nome };

    /// <summary>Sem o nome, o texto do parecer, as notas nem a modalidade, que não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"{nameof(ParecerRelidoDto)} {InscricaoId}";
}
