namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

using static ProcessosGerados;

public sealed class PropriedadesDaClassificacaoTests
{
    [Fact(DisplayName = "O sorteio produz processo concluído com vaga pela 2ª opção, empate na 2ª opção, sobra não calculada e remanejamento para as duas opções: as outras propriedades não passam no vazio")]
    public void Calcular_SorteioAlcancaASegundaOpcao()
    {
        int comVaga = 0, comEmpate = 0, comSobraNaoCalculada = 0, comRemanejadaNasDuas = 0;
        Verificar(processo =>
        {
            ClassificacaoCalculada resultado = processo.Classificar();
            IReadOnlyList<ClassificacaoDaOferta> ofertas = resultado.Ofertas;
            comVaga += resultado is ClassificacaoConcluida && ofertas.Any(static oferta => oferta.Preenchidas.Any(vaga => OpcaoDe(oferta, vaga.InscricaoId) == 2)) ? 1 : 0;
            comEmpate += ofertas.Any(static oferta => oferta.Disputa is { } disputa && OpcaoDe(oferta, disputa.Inscricoes[0]) == 2) ? 1 : 0;
            comSobraNaoCalculada += ofertas.Any(static oferta => oferta.Disputa is null && oferta.Vagas.Any(static vagas => vagas.NaoCalculadas > 0)) ? 1 : 0;
            comRemanejadaNasDuas += processo.Opcoes == 2 && new[] { 1, 2 }.All(opcao => ofertas.Any(oferta => oferta.Preenchidas.Any(vaga => Remanejada(vaga) && OpcaoDe(oferta, vaga.InscricaoId) == opcao))) ? 1 : 0;
            return true;
        }, execucoes: 2000);

        new[] { comVaga, comEmpate, comSobraNaoCalculada, comRemanejadaNasDuas }.Should().OnlyContain(static vezes => vezes > 0);
    }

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

    [Fact(DisplayName = "Só recebe ou disputa vaga quem escolheu o curso e não foi eliminado nele")]
    public void Calcular_VagaSoDeQuemClassificou() => Verificar(static processo =>
        processo.Classificar().Ofertas.All(static oferta =>
        {
            HashSet<Guid> podemReceber = [.. oferta.Participacoes.Where(static p => p.Nota is not null).Select(static p => p.InscricaoId)];
            return oferta.Preenchidas.All(vaga => podemReceber.Contains(vaga.InscricaoId))
                && oferta.Participacoes.Where(static p => p.EmDisputaPelaUltimaVaga).All(p => podemReceber.Contains(p.InscricaoId));
        }));

    [Fact(DisplayName = "A 2ª opção não tira a vaga de ninguém da 1ª: na própria modalidade, as primeiras vagas são as do processo sem as segundas opções")]
    public void Calcular_SegundaOpcaoNaoDesloca() => Verificar(static processo =>
    {
        IReadOnlyList<ClassificacaoDaOferta> semSegundas = processo.Classificar([.. processo.NoCalculo.Select(SoComAPrimeira)]).Ofertas;
        return processo.Opcoes == 1 || processo.Classificar().Ofertas.Zip(semSegundas).All(static par =>
        {
            VagaPreenchida[] daPrimeira = [.. par.Second.Preenchidas.Where(static vaga => !Remanejada(vaga))];
            return par.First.Preenchidas.Take(daPrimeira.Length).SequenceEqual(daPrimeira);
        });
    });

    [Fact(DisplayName = "Com duas opções, as vagas são ocupadas nesta ordem: 1ª opção, 2ª opção, remanejadas para a 1ª e remanejadas para a 2ª")]
    public void Calcular_DuasOpcoes_RemanejaSoNoFim() => Verificar(static processo =>
        processo.Opcoes == 1 || processo.Classificar().Ofertas.All(static oferta =>
        {
            (bool Remanejada, int Opcao)[] passos = [.. oferta.Preenchidas.Select(vaga => (Remanejada(vaga), OpcaoDe(oferta, vaga.InscricaoId)))];
            return passos.SequenceEqual(passos.Order());
        }));

    [Fact(DisplayName = "As vagas de cada curso são contadas de 1 em diante, sem repetir nem pular")]
    public void Calcular_OrdemDePreenchimentoContinua() => Verificar(static processo =>
        processo.Classificar().Ofertas.All(static oferta =>
            oferta.Preenchidas.Select(static vaga => vaga.OrdemDePreenchimento).SequenceEqual(Enumerable.Range(1, oferta.Preenchidas.Count))));

    [Fact(DisplayName = "No cálculo concluído, não sobra vaga a que alguém sem vaga pudesse concorrer")]
    public void Calcular_NaoSobraVagaComCandidato() => Verificar(static processo =>
    {
        if (processo.Classificar() is not ClassificacaoConcluida concluida)
            return true;
        HashSet<Guid> comVaga = [.. concluida.Ofertas.SelectMany(static oferta => oferta.Preenchidas).Select(static vaga => vaga.InscricaoId)];
        ILookup<Guid, string> modalidades = ModalidadesDe(processo);
        Dictionary<string, string[]> aceitas = processo.Linhas.ToDictionary(static linha => linha.Modalidade, static linha => (string[])[linha.Modalidade, .. linha.Destinos]);
        return concluida.Ofertas.All(oferta => oferta.Vagas.Where(static vagas => vagas.SemCandidato > 0).All(vagas =>
            !oferta.Participacoes.Any(p => p.Nota is not null && !comVaga.Contains(p.InscricaoId) && modalidades[p.InscricaoId].Intersect(aceitas[vagas.Modalidade]).Any())));
    });

    [Fact(DisplayName = "Toda opção de curso de toda pessoa sai uma vez: com nota e posição, ou eliminada sem as duas")]
    public void Calcular_TodaOpcaoTemResultado() => Verificar(static processo =>
    {
        IReadOnlyList<ClassificacaoDaOferta> ofertas = processo.Classificar().Ofertas;
        (Guid, Guid, int)[] calculadas = [.. ofertas.SelectMany(static oferta => oferta.Participacoes
            .Select(p => (p.InscricaoId, oferta.OfertaCursoOrigemId, p.NumeroDaOpcao)))];
        return calculadas.Order().SequenceEqual(processo.NoCalculo.SelectMany(OpcoesDe).Order())
            && ofertas.SelectMany(static oferta => oferta.Participacoes).All(static p => p.Nota is null == p.Posicao is null);
    });

    [Fact(DisplayName = "Só há lista de espera quando nenhum curso parou por empate, e só aí nada fica sem calcular")]
    public void Calcular_ListaSoNoCalculoConcluido() => Verificar(static processo =>
    {
        ClassificacaoCalculada resultado = processo.Classificar();
        return resultado is ClassificacaoConcluida == resultado.Ofertas.All(static oferta => oferta.Disputa is null)
            && (resultado is not ClassificacaoConcluida || resultado.Ofertas.SelectMany(static oferta => oferta.Vagas).All(static vagas => vagas.NaoCalculadas == 0));
    });

    [Fact(DisplayName = "As listas seguem os cursos e as modalidades do resultado, na mesma ordem")]
    public void Calcular_ListasNaOrdemDoResultado() => Verificar(static processo =>
        processo.Classificar() is not ClassificacaoConcluida concluida
        || concluida.ListasDeEspera.Select(static lista => lista.OfertaCursoOrigemId).SequenceEqual(concluida.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId))
            && concluida.ListasDeEspera.Zip(concluida.Ofertas).All(static par => par.First.Modalidades.Select(static lista => lista.Modalidade)
                .SequenceEqual(par.Second.Vagas.Select(static vagas => vagas.Modalidade))));

    [Fact(DisplayName = "Em cada modalidade do curso indicado espera exatamente quem tem posição nele, não tem vaga no processo e concorre nela: a 1ª opção, depois a 2ª, cada uma na ordem da posição")]
    public void Calcular_EsperaQuemNaoTemVaga() => Verificar(static processo =>
    {
        if (processo.Classificar() is not ClassificacaoConcluida concluida)
            return true;
        HashSet<Guid> comVaga = [.. concluida.Ofertas.SelectMany(static oferta => oferta.Preenchidas).Select(static vaga => vaga.InscricaoId)];
        ILookup<Guid, string> modalidades = ModalidadesDe(processo);
        Dictionary<Guid, Guid?> espera = processo.NoCalculo.ToDictionary(static pessoa => pessoa.Dados.InscricaoId, static pessoa => pessoa.Dados.Opcoes.ListaDeEspera);
        return concluida.ListasDeEspera.Zip(concluida.Ofertas).All(par => par.First.Modalidades.All(lista => EsperamNaOrdem(lista, [.. par.Second.Participacoes
                .Where(p => p.Posicao is not null && espera[p.InscricaoId] == par.First.OfertaCursoOrigemId && !comVaga.Contains(p.InscricaoId) && modalidades[p.InscricaoId].Contains(lista.Modalidade))
                .OrderBy(static p => p.NumeroDaOpcao).ThenBy(static p => p.Posicao!.Posicao)])));
    });

    // A marca do empate vale só entre pessoas da mesma opção que esperam na mesma modalidade.
    private static bool EsperamNaOrdem(ListaDeEsperaDaModalidade lista, IReadOnlyList<ParticipacaoNaClassificacao> esperadas) =>
        lista.Colocacoes.Select(static colocacao => (colocacao.Colocacao, colocacao.InscricaoId, Empatada: colocacao.EmpateSemCriterio is not null))
            .SequenceEqual(esperadas.Select((p, indice) => (indice + 1, p.InscricaoId, p.Posicao!.EmpateSemCriterio is not null
                && esperadas.Any(outra => outra != p && outra.NumeroDaOpcao == p.NumeroDaOpcao && outra.Posicao!.EmpateSemCriterio == p.Posicao.EmpateSemCriterio))));

    private static PessoaNoCalculo SoComAPrimeira(PessoaNoCalculo pessoa) => pessoa.Escolhendo(pessoa.Dados.Opcoes.Primeira!.Value);

    private static bool Remanejada(VagaPreenchida vaga) => vaga.ModalidadeDaVaga != vaga.ModalidadeUtilizada;

    private static int OpcaoDe(ClassificacaoDaOferta oferta, Guid inscricao) => oferta.Participacoes.Single(p => p.InscricaoId == inscricao).NumeroDaOpcao;

    private static ILookup<Guid, string> ModalidadesDe(ProcessoGerado processo) => processo.NoCalculo
        .SelectMany(static pessoa => pessoa.Dados.ModalidadesPorOferta.Values.First().Select(modalidade => (pessoa.Dados.InscricaoId, modalidade)))
        .ToLookup(static par => par.InscricaoId, static par => par.modalidade);

    private static IEnumerable<(Guid Inscricao, Guid Oferta, int Opcao)> OpcoesDe(PessoaNoCalculo pessoa)
    {
        yield return (pessoa.Dados.InscricaoId, pessoa.Dados.Opcoes.Primeira!.Value, 1);
        if (pessoa.Dados.Opcoes.Segunda is { } segunda)
            yield return (pessoa.Dados.InscricaoId, segunda, 2);
    }
}
