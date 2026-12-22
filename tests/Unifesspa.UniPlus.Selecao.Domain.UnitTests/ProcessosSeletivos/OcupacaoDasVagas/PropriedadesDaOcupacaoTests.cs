namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using FsCheck;
using FsCheck.Fluent;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using static OfertasDeTeste;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>
/// O que vale para qualquer quadro, qualquer lista de destinos e quaisquer pessoas, com empates sem critério incluídos. Quando o cálculo
/// para numa disputa, as mesmas propriedades valem para as vagas já preenchidas.
/// </summary>
public sealed class PropriedadesDaOcupacaoTests
{
    private static readonly string[] Codigos = ["AC", "LI_EP", "LB_PPI", "LB_Q"];

    [Fact(DisplayName = "Ninguém fica com duas vagas")]
    public void Ocupar_QualquerOferta_CadaPessoaTemNoMaximoUmaVaga() => Verificar(static caso =>
        Resumir(caso).Preenchidas.DistinctBy(static vaga => vaga.InscricaoId).Count() == Resumir(caso).Preenchidas.Count);

    [Fact(DisplayName = "Por modalidade, preenchidas, sem candidato, em disputa e não calculadas somam o quadro de vagas")]
    public void Ocupar_QualquerOferta_AsVagasSomamOQuadro() => Verificar(static caso => caso.Linhas.All(linha =>
        linha.Vagas == Resumir(caso).Preenchidas.Count(vaga => vaga.ModalidadeDaVaga == linha.Modalidade) + Resumir(caso).Outras(linha.Modalidade)));

    [Fact(DisplayName = "Quem ocupa a vaga concorre na modalidade utilizada, que é a da vaga ou um destino dela")]
    public void Ocupar_QualquerOferta_QuemOcupaConcorreNaModalidadeUtilizada() => Verificar(static caso => Resumir(caso).Preenchidas.All(vaga =>
        caso.Concorre(Numero(vaga.InscricaoId), vaga.ModalidadeUtilizada)
        && caso.Linhas.Single(linha => linha.Modalidade == vaga.ModalidadeDaVaga).Utilizaveis().Contains(vaga.ModalidadeUtilizada)));

    [Fact(DisplayName = "UNI-REQ-0267: a mesma ordem vale em todas as modalidades, e ninguém sem vaga vê a sua ocupada por quem vem depois")]
    public void Ocupar_QualquerOferta_NinguemEPreterido() => Verificar(static caso => caso.SemVaga(Resumir(caso)).All(pessoa =>
        Resumir(caso).Preenchidas.Where(vaga => caso.Concorre(pessoa, vaga.ModalidadeUtilizada)).All(vaga => Numero(vaga.InscricaoId) < pessoa)));

    [Fact(DisplayName = "A vaga só fica sem candidato quando ninguém sem vaga concorre na modalidade dela nem nos destinos")]
    public void Ocupar_QualquerOferta_SoSobraVagaQueNinguemPodeReceber() => Verificar(static caso => caso.Linhas
        .Where(linha => Resumir(caso).SemCandidato.GetValueOrDefault(linha.Modalidade) > 0)
        .All(linha => !caso.SemVaga(Resumir(caso)).Any(pessoa => linha.Utilizaveis().Any(modalidade => caso.Concorre(pessoa, modalidade)))));

    [Fact(DisplayName = "O resultado é o mesmo com a entrada embaralhada")]
    public void Ocupar_EntradaEmbaralhada_DevolveOMesmoResultado() => Verificar(static caso =>
        EmTexto(Resumir(caso)) == EmTexto(Resumir(caso, static ordem => new([.. ordem.Posicoes.Reverse()]))));

    [Fact(DisplayName = "Quando nenhuma vaga sobra na própria modalidade, o resultado é o mesmo sem os destinos")]
    public void Ocupar_SemSobra_IgualAOcupacaoSemRemanejamento() => Verificar(static caso =>
    {
        Resumo semDestinos = Resumir(caso with { Linhas = [.. caso.Linhas.Select(static linha => new Linha(linha.Modalidade, linha.Vagas))] });
        return semDestinos.SemCandidato.Values.Any(static vagas => vagas > 0) || EmTexto(Resumir(caso)) == EmTexto(semDestinos);
    });

    [Fact(DisplayName = "A disputa só existe quando as pessoas empatadas são mais do que as vagas, e nenhuma delas recebeu vaga")]
    public void Ocupar_ComDisputa_NinguemEEscolhidoEntreAsEmpatadas() => Verificar(static caso => Resumir(caso).Disputa is not VagasEmDisputa disputa
        || (disputa.Vagas > 0 && disputa.Inscricoes.Count > disputa.Vagas
            && disputa.Inscricoes.All(pessoa => caso.Empate(Numero(pessoa)) is not null && caso.SemVaga(Resumir(caso)).Contains(Numero(pessoa)))));

    [Fact(DisplayName = "Trocar as posições dentro do mesmo empate não muda quem tem vaga, em qual modalidade, nem a disputa")]
    public void Ocupar_PosicoesTrocadasNoMesmoEmpate_DevolveAsMesmasVagas() => Verificar(static caso =>
        SemAOrdemDePreenchimento(Resumir(caso)) == SemAOrdemDePreenchimento(Resumir(caso, InverterCadaEmpate)));

    private static void Verificar(Func<Caso, bool> propriedade) =>
        Check.One(Config.QuickThrowOnFailure.WithMaxTest(500), Prop.ForAll(Casos().ToArbitrary(), propriedade));

    // A oferta sem nenhuma vaga não existe: a configuração a recusa.
    private static Gen<Caso> Casos() =>
        from linhas in Gen.CollectToArray(Codigos, LinhaDe).Where(static linhas => linhas.Any(static linha => linha.Vagas > 0))
        from pessoas in Gen.SubListOf(Codigos).Where(static modalidades => modalidades.Count > 0)
            .Select(static modalidades => string.Join(' ', modalidades)).ArrayOf()
        from iguaisAAnterior in Gen.Frequency((3, Gen.Constant(false)), (1, Gen.Constant(true))).ArrayOf(pessoas.Length)
        select new Caso(linhas, pessoas, iguaisAAnterior);

    private static Gen<Linha> LinhaDe(string modalidade) =>
        from vagas in Gen.Choose(0, 3)
        from destinos in Gen.Shuffle(Codigos.Where(codigo => codigo != modalidade).ToArray())
        from quantos in Gen.Choose(0, destinos.Length)
        select new Linha(modalidade, vagas, [.. destinos.Take(quantos)]);

    private static Resumo Resumir(Caso caso) => Resumir(caso, static ordem => ordem);

    private static Resumo Resumir(Caso caso, Func<OrdemCalculada, OrdemCalculada> entrada) =>
        OcupacaoDaOferta.Ocupar(Vagas(caso.Linhas), Oferta, entrada(Ordem(caso.Pessoas.Length, caso.Empate)), Modalidades(caso.Pessoas)) switch
        {
            OcupacaoConcluida concluida => new(concluida.Preenchidas, concluida.SemCandidato, null, new Dictionary<string, int>()),
            OcupacaoInterrompidaPorEmpate parada => new(parada.Preenchidas, parada.SemCandidato, parada.Disputa, parada.NaoCalculadas),
            _ => throw new InvalidOperationException("A oferta do teste declara o preenchimento e a regra do momento."),
        };

    private static string EmTexto(Resumo resumo) => string.Join(';',
        [.. resumo.Preenchidas, .. resumo.SemCandidato.Cast<object>(), .. resumo.NaoCalculadas.Cast<object>(),
            $"{resumo.Disputa} {string.Join(',', resumo.Disputa?.Inscricoes ?? [])}"]);

    private static OrdemCalculada InverterCadaEmpate(OrdemCalculada ordem) => new([.. ordem.Posicoes
        .GroupBy(static posicao => (posicao.EmpateSemCriterio, SemEmpate: posicao.EmpateSemCriterio is null ? posicao.Posicao : 0))
        .SelectMany(static grupo => grupo.Zip(grupo.Reverse(), static (posicao, outra) => posicao with { InscricaoId = outra.InscricaoId }))]);

    private static string SemAOrdemDePreenchimento(Resumo resumo) => EmTexto(resumo with
    {
        Preenchidas = [.. resumo.Preenchidas.Select(static vaga => vaga with { OrdemDePreenchimento = 0 }).OrderBy(static vaga => vaga.InscricaoId)],
        Disputa = resumo.Disputa is null ? null : resumo.Disputa with { Inscricoes = [.. resumo.Disputa.Inscricoes.Order()] },
    });

    /// <summary>As duas formas do resultado, com a disputa nula quando o cálculo foi até o fim.</summary>
    private sealed record Resumo(
        IReadOnlyList<VagaPreenchida> Preenchidas,
        IReadOnlyDictionary<string, int> SemCandidato,
        VagasEmDisputa? Disputa,
        IReadOnlyDictionary<string, int> NaoCalculadas)
    {
        internal int Outras(string modalidade) => SemCandidato.GetValueOrDefault(modalidade) + NaoCalculadas.GetValueOrDefault(modalidade)
            + (Disputa?.ModalidadeDaVaga == modalidade ? Disputa.Vagas : 0);
    }

    /// <summary>O quadro e as pessoas gerados. A pessoa de <paramref name="IguaisAAnterior"/> empata, sem critério, com a que vem antes dela.</summary>
    private sealed record Caso(Linha[] Linhas, string[] Pessoas, bool[] IguaisAAnterior)
    {
        public override string ToString() => $"{string.Join(" | ", Linhas.Select(static linha => $"{linha.Modalidade}={linha.Vagas}>{string.Join(',', linha.Destinos)}"))}"
            + $" :: {string.Join(" | ", Pessoas)} :: {string.Join(',', IguaisAAnterior)}";

        internal int? Empate(int posicao)
        {
            int primeira = posicao;
            while (primeira > 1 && IguaisAAnterior[primeira - 1])
            {
                primeira--;
            }

            bool empatada = primeira < posicao || (posicao < Pessoas.Length && IguaisAAnterior[posicao]);
            return empatada ? primeira : null;
        }

        internal bool Concorre(int pessoa, string modalidade) => Pessoas[pessoa - 1].Split(' ').Contains(modalidade);

        internal IEnumerable<int> SemVaga(Resumo resumo) =>
            Enumerable.Range(1, Pessoas.Length).Except(resumo.Preenchidas.Select(static vaga => Numero(vaga.InscricaoId)));
    }
}
