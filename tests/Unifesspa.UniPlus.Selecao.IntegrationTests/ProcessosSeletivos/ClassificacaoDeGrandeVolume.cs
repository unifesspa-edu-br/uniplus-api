namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

using static ResultadosDaClassificacaoDeTeste;

/// <summary>
/// Um resultado inventado do tamanho de um processo grande: cada curso é a primeira opção de 500 pessoas e a segunda de outras 500, uma em
/// cada dez é eliminada, e quem tem o curso como primeira opção ocupa as vagas ou entra na lista de espera de quatro modalidades.
/// </summary>
internal static class ClassificacaoDeGrandeVolume
{
    internal const int Inscricoes = 20_000;
    private const int Cursos = 40;
    private const int VagasPorModalidade = 5;

    /// <summary>A última modalidade tem menos candidatos do que vagas: três são ocupadas por quem concorre na ampla, e duas sobram.</summary>
    private const int VagasRemanejadas = 3;

    private static readonly string[] Modalidades = ["AC", "LI_EP", "LI_PCD", "LI_Q", "LI_PPI", "LB_EP", "LB_PCD", "LB_Q", "LB_PPI", "AC_PCD"];
    private static readonly int VagasOcupadas = ((Modalidades.Length - 1) * VagasPorModalidade) + VagasRemanejadas;
    private static readonly Guid[] Ofertas = [.. Enumerable.Range(0, Cursos).Select(static _ => Guid.CreateVersion7())];

    /// <summary>As linhas que o resultado grava em cada tabela.</summary>
    internal static readonly IReadOnlyDictionary<string, long> LinhasPorTabela = new Dictionary<string, long>
    {
        ["calculos_da_classificacao"] = 1,
        ["ofertas_do_calculo"] = 40,
        ["vagas_da_oferta_no_calculo"] = 400,
        ["participacoes_na_classificacao"] = 40_000,
        ["edicoes_comparadas_na_nota"] = 80_000,
        ["eliminacoes_da_classificacao"] = 18_000,
        ["classificados_nas_vagas"] = 1_920,
        ["colocacoes_na_lista_de_espera"] = 64_320,
        ["inscricoes_no_calculo"] = 20_000,
    };

    internal static ClassificacaoConcluida Montar(Guid[] inscricoes)
    {
        Pessoa[] pessoas = [.. inscricoes.Select(static (inscricao, indice) => new Pessoa(inscricao, indice))];
        (ClassificacaoDaOferta Oferta, ListaDeEsperaMontada Lista)[] cursos = [.. Enumerable.Range(0, Cursos).Select(curso => MontarCurso(curso, pessoas))];
        return new([.. cursos.Select(static curso => curso.Oferta)], [.. cursos.Select(static curso => curso.Lista)]);
    }

    private static (ClassificacaoDaOferta Oferta, ListaDeEsperaMontada Lista) MontarCurso(int curso, Pessoa[] pessoas)
    {
        Pessoa[] participantes = [.. pessoas.Where(pessoa => pessoa.Primeira == curso || pessoa.Segunda == curso)];
        Pessoa[] classificadas = [.. participantes.Where(static pessoa => !pessoa.Eliminada).OrderByDescending(static pessoa => pessoa.Nota)];
        Pessoa[] daPrimeiraOpcao = [.. classificadas.Where(pessoa => pessoa.Primeira == curso)];
        IEnumerable<ParticipacaoNaClassificacao> participacoes = classificadas.Select((pessoa, indice) => Classificada(pessoa, curso, indice + 1))
            .Concat(participantes.Where(static pessoa => pessoa.Eliminada).Select(pessoa => Eliminada(pessoa, curso)));
        ClassificacaoDaOferta oferta = new(Ofertas[curso], [.. participacoes], [.. Modalidades.Select(VagasDa)],
            [.. daPrimeiraOpcao.Take(VagasOcupadas).Select(Ocupar)], null);
        return (oferta, new(Ofertas[curso], ListasDeEspera([.. daPrimeiraOpcao.Skip(VagasOcupadas)])));
    }

    private static ParticipacaoNaClassificacao Classificada(Pessoa pessoa, int curso, int posicao) => new(
        pessoa.Inscricao, pessoa.OpcaoNo(curso), pessoa.Concorre, EdicoesDaClassificada(pessoa),
        pessoa.NotaFinal,
        new(posicao, pessoa.Inscricao, null, null), false);

    private static ParticipacaoNaClassificacao Eliminada(Pessoa pessoa, int curso) => new(
        pessoa.Inscricao, pessoa.OpcaoNo(curso), pessoa.Concorre, new(EdicoesDaEliminada(pessoa), null), null, null, false);

    private static ResultadoDaEscolhaDaEdicao EdicoesDaClassificada(Pessoa pessoa)
    {
        EdicaoDoEnemComparada usada = new(ComResultado(2025), pessoa.NotaFinal, []);
        return (pessoa.Turma % 4) switch
        {
            0 => SoUmaValida(usada, EliminadaPeloCorte(2024, pessoa.Nota - 10m)),
            1 => new([Valida(2024, pessoa.Nota - 10m), usada], new(usada, MotivoDaEscolhaDaEdicao.MaiorNota, null)),
            2 => new([Valida(2024, pessoa.Nota), usada], new(usada, MotivoDaEscolhaDaEdicao.DesempatePorArea, AreaDoEnem.Redacao)),
            _ => new([Valida(2024, pessoa.Nota), usada], new(usada, MotivoDaEscolhaDaEdicao.EdicaoMaisRecente, null)),
        };
    }

    // Metade não tem nota em nenhuma das edições: numa faltou à Redação e na outra não há resultado do INEP.
    private static EdicaoDoEnemComparada[] EdicoesDaEliminada(Pessoa pessoa) => pessoa.Turma % 20 == 0
        ? [new(ComResultado(2024, faltouARedacao: true), SemOFator(380m), [Corte, Falta]), new(SemResultado(2025), null, [Falta])]
        : [EliminadaPeloCorte(2024, 390m), EliminadaPeloCorte(2025, 395m)];

    private static VagasDaModalidadeNoCalculo VagasDa(string modalidade) => modalidade == Modalidades[^1]
        ? new(modalidade, VagasPorModalidade, VagasRemanejadas, VagasPorModalidade - VagasRemanejadas, 0, 0, null)
        : new(modalidade, VagasPorModalidade, VagasPorModalidade, 0, 0, 0, null);

    private static VagaPreenchida Ocupar(Pessoa pessoa, int indice)
    {
        string daVaga = Modalidades[indice / VagasPorModalidade];
        return new(indice + 1, pessoa.Inscricao, daVaga, daVaga == Modalidades[^1] ? Modalidades[0] : daVaga);
    }

    private static ListaDeEsperaDaModalidade[] ListasDeEspera(Pessoa[] semVaga) =>
        [.. Modalidades.Select((modalidade, ordem) => new ListaDeEsperaDaModalidade(modalidade,
            [.. semVaga.Where(pessoa => pessoa.ConcorreNa(ordem)).Select(static (pessoa, indice) => new ColocacaoNaListaDeEspera(indice + 1, pessoa.Inscricao, null))]))];

    /// <summary>Uma pessoa fictícia: tudo o que ela tem sai da posição dela na lista de inscrições.</summary>
    private sealed record Pessoa(Guid Inscricao, int Indice)
    {
        internal int Primeira => Indice % Cursos;
        internal int Turma => Indice / Cursos;
        internal int Segunda => (Primeira + 1 + (Turma % (Cursos - 1))) % Cursos;
        internal bool Eliminada => Turma % 10 == 0;
        internal bool TemAcrescimo => Turma % 5 == 1;

        // 7919 não tem divisor em comum com 20.000: cada pessoa fica com uma nota diferente, de 590,02 a 990,00, fora da ordem de inscrição.
        internal decimal Nota => 990m - (Indice * 7919 % Inscricoes * 0.02m);

        internal NotaFinalDaOferta NotaFinal => TemAcrescimo ? new(Nota, Math.Round(Nota / 1.15m, 2), true) : SemOFator(Nota);

        internal IReadOnlyList<string> Concorre => [.. Modalidades.Where((_, ordem) => ConcorreNa(ordem)).Order(StringComparer.Ordinal)];

        internal int OpcaoNo(int curso) => Primeira == curso ? 1 : 2;

        // Todas as pessoas concorrem na ampla concorrência, a primeira modalidade, e em três das outras nove.
        internal bool ConcorreNa(int modalidade) => modalidade == 0 || (Turma + modalidade) % 3 == 0;
    }
}
