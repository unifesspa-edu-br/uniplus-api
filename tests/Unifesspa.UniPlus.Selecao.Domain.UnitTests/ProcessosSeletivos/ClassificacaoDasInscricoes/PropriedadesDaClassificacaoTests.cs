namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

using static ProcessosGerados;

public sealed class PropriedadesDaClassificacaoTests
{
    [Fact(DisplayName = "Ninguém recebe duas vagas no processo")]
    public void Calcular_NinguemRecebeDuasVagas() => Verificar(static processo =>
    {
        Guid[] comVaga = [.. processo.Classificar().Ofertas.SelectMany(static oferta => oferta.Preenchidas).Select(static vaga => vaga.InscricaoId)];
        return comVaga.Distinct().Count() == comVaga.Length;
    });

    [Fact(DisplayName = "Em cada modalidade, as vagas ofertadas são a soma das preenchidas, sem candidato, em disputa e não calculadas")]
    public void Calcular_AsParcelasSomamAsVagasOfertadas() => Verificar(static processo =>
        processo.Classificar().Ofertas.SelectMany(static oferta => oferta.Vagas).All(static vagas =>
            vagas.Ofertadas == vagas.Preenchidas + vagas.SemCandidato + vagas.EmDisputa + vagas.NaoCalculadas
            && (vagas.EmDisputa > 0) == (vagas.ModalidadeUtilizadaNaDisputa is not null)));

    [Fact(DisplayName = "Só recebe ou disputa vaga quem tem o curso como 1ª opção e não foi eliminado")]
    public void Calcular_VagaSoDaPrimeiraOpcao() => Verificar(static processo =>
        processo.Classificar().Ofertas.All(static oferta =>
        {
            HashSet<Guid> podemReceber = [.. oferta.Participacoes.Where(static p => p.NumeroDaOpcao == 1 && p.Nota is not null).Select(static p => p.InscricaoId)];
            return oferta.Preenchidas.All(vaga => podemReceber.Contains(vaga.InscricaoId))
                && oferta.Participacoes.Where(static p => p.EmDisputaPelaUltimaVaga).All(p => podemReceber.Contains(p.InscricaoId));
        }));

    [Fact(DisplayName = "Toda opção de curso de toda pessoa sai uma vez: com nota e posição, ou eliminada sem as duas")]
    public void Calcular_TodaOpcaoTemResultado() => Verificar(static processo =>
    {
        IReadOnlyList<ClassificacaoDaOferta> ofertas = processo.Classificar().Ofertas;
        (Guid, Guid, int)[] calculadas = [.. ofertas.SelectMany(static oferta => oferta.Participacoes
            .Select(p => (p.InscricaoId, oferta.OfertaCursoOrigemId, p.NumeroDaOpcao)))];
        return calculadas.Order().SequenceEqual(processo.NoCalculo.SelectMany(OpcoesDe).Order())
            && ofertas.SelectMany(static oferta => oferta.Participacoes).All(static p => p.Nota is null == p.Posicao is null);
    });

    [Fact(DisplayName = "Só há lista de espera no processo de uma opção em que nenhum curso parou por empate")]
    public void Calcular_ListaSoNoCalculoConcluido() => Verificar(static processo =>
    {
        ClassificacaoCalculada resultado = processo.Classificar();
        return resultado is ClassificacaoConcluida == (processo.Opcoes == 1 && resultado.Ofertas.All(static oferta => oferta.Disputa is null));
    });

    [Fact(DisplayName = "As listas seguem os cursos e as modalidades do resultado, na mesma ordem")]
    public void Calcular_ListasNaOrdemDoResultado() => Verificar(static processo =>
        processo.Classificar() is not ClassificacaoConcluida concluida
        || concluida.ListasDeEspera.Select(static lista => lista.OfertaCursoOrigemId).SequenceEqual(concluida.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId))
            && concluida.ListasDeEspera.Zip(concluida.Ofertas).All(static par => par.First.Modalidades.Select(static lista => lista.Modalidade)
                .SequenceEqual(par.Second.Vagas.Select(static vagas => vagas.Modalidade))));

    [Fact(DisplayName = "Em cada modalidade espera exatamente quem tem posição, não tem vaga no processo e concorre nela, na ordem da posição")]
    public void Calcular_EsperaQuemNaoTemVaga() => Verificar(static processo =>
    {
        if (processo.Classificar() is not ClassificacaoConcluida concluida)
            return true;
        HashSet<Guid> comVaga = [.. concluida.Ofertas.SelectMany(static oferta => oferta.Preenchidas).Select(static vaga => vaga.InscricaoId)];
        ILookup<Guid, string> modalidades = processo.NoCalculo
            .SelectMany(static pessoa => pessoa.Dados.ModalidadesPorOferta.Values.First().Select(modalidade => (pessoa.Dados.InscricaoId, modalidade)))
            .ToLookup(static par => par.InscricaoId, static par => par.modalidade);
        return concluida.ListasDeEspera.Zip(concluida.Ofertas).All(par => par.First.Modalidades.All(lista => lista.Colocacoes.SequenceEqual(
            par.Second.Participacoes
                .Where(p => p.Posicao is not null && !comVaga.Contains(p.InscricaoId) && modalidades[p.InscricaoId].Contains(lista.Modalidade))
                .OrderBy(static p => p.Posicao!.Posicao)
                .Select(static (p, indice) => new ColocacaoNaListaDeEspera(indice + 1, p.InscricaoId, p.Posicao!.EmpateSemCriterio)))));
    });

    private static IEnumerable<(Guid Inscricao, Guid Oferta, int Opcao)> OpcoesDe(PessoaNoCalculo pessoa)
    {
        yield return (pessoa.Dados.InscricaoId, pessoa.Dados.Opcoes.Primeira!.Value, 1);
        if (pessoa.Dados.Opcoes.Segunda is { } segunda)
            yield return (pessoa.Dados.InscricaoId, segunda, 2);
    }
}
