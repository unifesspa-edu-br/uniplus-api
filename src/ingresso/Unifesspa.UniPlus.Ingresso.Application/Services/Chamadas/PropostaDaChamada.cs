namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using System.Security.Cryptography;
using System.Text.Json;

using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>A lista de convocados que uma chamada teria, tirada do resultado definitivo publicado.</summary>
/// <param name="Numero">O número da chamada proposta.</param>
/// <param name="AtoDaClassificacaoId">O ato do resultado de onde a lista saiu.</param>
/// <param name="VersaoConfiguracaoId">A versão do edital lida.</param>
/// <param name="Cursos">Os cursos do resultado, por código da oferta.</param>
public sealed record PropostaDaChamada(
    int Numero, Guid AtoDaClassificacaoId, Guid VersaoConfiguracaoId, IReadOnlyList<CursoDaProposta> Cursos)
{
    public int TotalDeConvocados => Cursos.Sum(static curso => curso.Convocados.Count);

    /// <summary>
    /// SHA-256, em hexadecimal, da chamada, do resultado, da versão do edital e de cada convocado. Quem consultou a
    /// lista e a recebe de novo com outro resumo está diante de outra lista.
    /// </summary>
    public string CalcularResumo() =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(ConteudoDoResumo())));

    // A ordem dos cursos e dos convocados é a da proposta, que não depende da ordem em que o resultado foi lido.
    private object ConteudoDoResumo() => new
    {
        Numero,
        AtoDaClassificacaoId,
        VersaoConfiguracaoId,
        Convocados = Cursos.SelectMany(static curso => curso.Convocados.Select(convocado => new
        {
            convocado.InscricaoId,
            curso.OfertaCursoId,
            Modalidade = convocado.Grupo.Modalidade.Codigo,
            convocado.Posicao,
            Tipo = convocado.Tipo.Codigo(),
        })),
    };
}

/// <summary>Um curso na proposta, com as vagas do resultado e quem será convocado.</summary>
public sealed record CursoDaProposta(
    Guid OfertaCursoId,
    CopiaDaOfertaDeCurso Oferta,
    int VagasOfertadas,
    int VagasSemCandidato,
    IReadOnlyList<ConvocadoNaProposta> Convocados);

/// <summary>
/// Uma pessoa da proposta. A posição é a ordem em que a vaga foi preenchida no curso. A modalidade da vaga e o desempenho
/// servem a quem confere a lista: não entram no resumo nem na convocação.
/// </summary>
public sealed record ConvocadoNaProposta(
    Guid InscricaoId,
    int Posicao,
    GrupoDeVagasDeOrigem Grupo,
    TipoDaConvocacao Tipo,
    string ModalidadeDaVaga,
    DesempenhoDoClassificado Desempenho)
{
    // A modalidade da pessoa não pode chegar a log pela representação em texto do registro.
    public override string ToString() => nameof(ConvocadoNaProposta);
}
