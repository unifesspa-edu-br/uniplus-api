namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Compara dois cálculos tabela por tabela, sem depender da ordem. Serve ao cálculo grande: a comparação de objetos aninhados confronta
/// cada item com todos os outros da coleção e não terminaria. As chaves vêm em cada linha, então a troca de pessoa ou de curso aparece.
/// </summary>
internal static class ComparacaoDoCalculoGravado
{
    internal static void ExigirIguais(CalculoDaClassificacao lido, CalculoDaClassificacao gravado)
    {
        lido.Should().BeEquivalentTo(gravado, static opcoes => opcoes
            .Excluding(static calculo => calculo.Ofertas).Excluding(static calculo => calculo.Inscricoes));
        CompararInscricoes(lido, gravado);
        CompararOfertas(lido, gravado);
        Comparar(lido, gravado, "participações", static c => Participacoes(c).Select(static p => (
            (p.CalculoId, p.InscricaoId, p.OfertaCursoOrigemId, p.NumeroDaOpcao, p.Situacao, string.Join(' ', p.Modalidades)),
            (p.NotaFinal, p.NotaSemAcrescimo, p.AcrescimoAplicado, p.Posicao, p.EmpateSemCriterio, p.Desempate, p.EmDisputaPelaUltimaVaga))));
        CompararEdicoes(lido, gravado);
        Comparar(lido, gravado, "vagas ocupadas", static c => Participacoes(c).Select(static p => p.Vaga).OfType<ClassificadoNaVaga>().Select(static v => (
            v.CalculoId, v.InscricaoId, v.OfertaCursoOrigemId, v.ModalidadeDaVaga, v.ModalidadeUtilizada, v.OrdemDoPreenchimento)));
        Comparar(lido, gravado, "lista de espera", static c => Participacoes(c).SelectMany(static p => p.Colocacoes).Select(static l => (
            l.CalculoId, l.OfertaCursoOrigemId, l.Modalidade, l.Colocacao, l.InscricaoId)));
    }

    private static void CompararOfertas(CalculoDaClassificacao lido, CalculoDaClassificacao gravado)
    {
        Comparar(lido, gravado, "ofertas", static c => c.Ofertas.Select(static o => (o.CalculoId, o.OfertaCursoOrigemId, o.Situacao)));
        Comparar(lido, gravado, "vagas da oferta", static c => c.Ofertas.SelectMany(static o => o.Vagas).Select(static v => (
            (v.CalculoId, v.OfertaCursoOrigemId, v.Modalidade),
            (v.Ofertadas, v.Preenchidas, v.SemCandidato, v.EmDisputa, v.NaoCalculadas, v.ModalidadeUtilizadaNaDisputa))));
    }

    private static void CompararInscricoes(CalculoDaClassificacao lido, CalculoDaClassificacao gravado) =>
        Comparar(lido, gravado, "inscrições", static c => c.Inscricoes.Select(static i => (
            i.CalculoId, i.InscricaoId, i.Sentido, i.ResumoDaSituacao, i.TemVaga)));

    private static void CompararEdicoes(CalculoDaClassificacao lido, CalculoDaClassificacao gravado)
    {
        Comparar(lido, gravado, "edições comparadas", static c => Edicoes(c).Select(static e => (
            (e.CalculoId, e.InscricaoId, e.OfertaCursoOrigemId, e.EtapaId, e.EdicaoCodigo),
            (e.Situacao, e.ValorComparado, e.ValorSemAcrescimo, e.NotasDasAreas, e.FaltouARedacao, e.Usada, e.MotivoDaEscolha, e.AreaDoDesempate))));
        Comparar(lido, gravado, "eliminações", static c => Edicoes(c).SelectMany(static e => e.Eliminacoes).Select(static e => (
            (e.CalculoId, e.InscricaoId, e.OfertaCursoOrigemId, e.EtapaId, e.EdicaoCodigo), (e.PosicaoDaRegra, e.RegraCodigo, e.RegraVersao))));
    }

    private static void Comparar<T>(
        CalculoDaClassificacao lido, CalculoDaClassificacao gravado, string parte, Func<CalculoDaClassificacao, IEnumerable<T>> linhas)
    {
        T[] doBanco = [.. linhas(lido)];
        HashSet<T> ausentes = [.. linhas(gravado)];
        doBanco.Length.Should().Be(ausentes.Count, $"a quantidade de linhas de {parte} lidas tem de ser a gravada");
        ausentes.ExceptWith(doBanco);
        ausentes.Take(3).Should().BeEmpty($"as linhas de {parte} lidas têm de ser as gravadas");
    }

    private static IEnumerable<ParticipacaoNoCalculo> Participacoes(CalculoDaClassificacao calculo) =>
        calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes);

    private static IEnumerable<EdicaoComparadaNaNota> Edicoes(CalculoDaClassificacao calculo) =>
        Participacoes(calculo).SelectMany(static participacao => participacao.Edicoes);
}
