namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class ConferenciaDasDistribuicoes
{
    internal static void Conferir(GradeDeInscricoesDoProcesso grade, ContagensDasDistribuicoes contagens)
    {
        List<string> mensagens = [];
        foreach (ContagemDaOpcaoDaOferta opcao in contagens.Opcoes)
        {
            ConferirOfertaEModalidades(grade, opcao, mensagens);
            if (grade.NumeroDeOpcoesDeCurso is null || opcao.Ordem > grade.NumeroDeOpcoesDeCurso)
            {
                mensagens.Add($"Oferta {opcao.OfertaCursoId}: ordem {opcao.Ordem} excede opções {grade.NumeroDeOpcoesDeCurso?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "nulas"}; inscrições {opcao.Inscricoes}.");
            }
        }
        ConferirTotais(contagens, grade.Ofertas.Count > 0, mensagens);
        if (mensagens.Count > 0) { throw new InvalidOperationException(string.Join(" ", mensagens)); }
    }

    private static void ConferirOfertaEModalidades(GradeDeInscricoesDoProcesso grade, ContagemDaOpcaoDaOferta opcao, List<string> mensagens)
    {
        OfertaDaGrade? oferta = grade.Ofertas.FirstOrDefault(item => item.OfertaCursoOrigemId == opcao.OfertaCursoId);
        if (oferta is null)
        {
            mensagens.Add($"Oferta {opcao.OfertaCursoId} ausente da grade; inscrições {opcao.Inscricoes}.");
            return;
        }
        foreach (ContagemDaModalidade modalidade in opcao.Modalidades.Where(item => !oferta.Modalidades.Any(atual => atual.Codigo == item.Codigo)))
        {
            mensagens.Add($"Oferta {opcao.OfertaCursoId}: modalidade ausente da grade; inscrições {modalidade.Inscricoes}.");
        }
    }

    private static void ConferirTotais(ContagensDasDistribuicoes contagens, bool gradeTemOfertas, List<string> mensagens)
    {
        long primeira = contagens.Opcoes.Where(static item => item.Ordem == 1).Sum(static item => item.Inscricoes);
        long segunda = contagens.Opcoes.Where(static item => item.Ordem == 2).Sum(static item => item.Inscricoes);
        if (gradeTemOfertas && primeira != contagens.TotalDeInscricoesEnviadas)
        {
            mensagens.Add($"Inscrições da opção 1: {primeira}; inscrições enviadas: {contagens.TotalDeInscricoesEnviadas}.");
        }
        if (segunda > primeira)
        {
            mensagens.Add($"Inscrições da opção 2: {segunda}; inscrições da opção 1: {primeira}.");
        }
    }
}
