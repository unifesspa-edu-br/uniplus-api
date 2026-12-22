namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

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

    private static IEnumerable<(Guid Inscricao, Guid Oferta, int Opcao)> OpcoesDe(PessoaNoCalculo pessoa)
    {
        yield return (pessoa.Dados.InscricaoId, pessoa.Dados.Opcoes.Primeira!.Value, 1);
        if (pessoa.Dados.Opcoes.Segunda is { } segunda)
            yield return (pessoa.Dados.InscricaoId, segunda, 2);
    }
}
