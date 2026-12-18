namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using System.Globalization;
using System.Text;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

/// <summary>Entrada declarada de uma oferta de curso.</summary>
public sealed class TurmaDeIngresso : EntityBase
{
    public Guid OfertaCursoId { get; private set; }
    public int Numero { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string NomeParaComparacao { get; private set; } = string.Empty;
    public int AnoDeIngresso { get; private set; }
    public int PeriodoDeIngresso { get; private set; }
    public int TotalDeVagas { get; private set; }
    public string IdentificadorDoCurriculoNoSistemaAcademico { get; private set; } = string.Empty;

    private TurmaDeIngresso() { }

    internal static TurmaDeIngresso Criar(Guid ofertaId, ValidacaoDaTurmaDeIngresso campos)
    {
        var turma = new TurmaDeIngresso { OfertaCursoId = ofertaId };
        turma.Aplicar(campos);
        return turma;
    }

    internal void Aplicar(ValidacaoDaTurmaDeIngresso campos)
    {
        Numero = campos.Numero!.Value;
        Nome = campos.Nome!;
        NomeParaComparacao = NormalizarNome(Nome);
        AnoDeIngresso = campos.Ano!.Value;
        PeriodoDeIngresso = campos.Periodo!.Value;
        TotalDeVagas = campos.Vagas!.Value;
        IdentificadorDoCurriculoNoSistemaAcademico = campos.Curriculo!;
    }

    internal static string NormalizarNome(string nome)
    {
        string decomposto = nome.Trim().Normalize(NormalizationForm.FormD);
        string semAcentos = new([.. decomposto.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark))]);
        return semAcentos.Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
