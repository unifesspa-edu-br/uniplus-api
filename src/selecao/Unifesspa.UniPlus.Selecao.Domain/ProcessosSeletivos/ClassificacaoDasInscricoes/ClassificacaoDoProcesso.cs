namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Calcula, num ato só, a nota, a ordem, as vagas e a lista de espera de todos os cursos do processo, a partir da versão publicada e das
/// inscrições.
/// </summary>
public static class ClassificacaoDoProcesso
{
    /// <returns>A classificação, ou <see cref="ClassificacaoImpedida"/> quando falta nota, dado de desempate ou o curso em que alguém espera vaga.</returns>
    /// <exception cref="ArgumentException">A mesma inscrição aparece mais de uma vez.</exception>
    /// <exception cref="InvalidOperationException">Uma inscrição escolheu curso que não é do processo, ou a leitura dela está incompleta ou tem mais opções que o processo.</exception>
    public static ResultadoDaClassificacao Calcular(RegrasDaClassificacaoDoProcesso regras, IReadOnlyCollection<PessoaNoCalculo> pessoas)
    {
        IReadOnlyList<OfertaOrdenada> ofertas = OrdenarOfertas(regras, pessoas);
        return Impedimento(ofertas) is { } impedida ? impedida : Classificar(regras, ofertas);
    }

    /// <summary>
    /// Procura a nota e o dado de desempate que faltam, sem distribuir as vagas: serve quando já se sabe que outra pendência impede a
    /// classificação, e as pessoas dadas são só parte das do processo.
    /// </summary>
    internal static ClassificacaoImpedida? ProcurarImpedimento(RegrasDaClassificacaoDoProcesso regras, IReadOnlyCollection<PessoaNoCalculo> pessoas) =>
        Impedimento(OrdenarOfertas(regras, pessoas));

    private static IReadOnlyList<OfertaOrdenada> OrdenarOfertas(RegrasDaClassificacaoDoProcesso regras, IReadOnlyCollection<PessoaNoCalculo> pessoas)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(pessoas);
        if (pessoas.DistinctBy(static pessoa => pessoa.Dados.InscricaoId).Count() != pessoas.Count)
            throw new ArgumentException("Cada inscrição entra uma só vez na classificação.", nameof(pessoas));
        ExigirOpcoesDoProcesso(regras.Vagas.OpcoesDeCurso, pessoas);
        ILookup<Guid, ParticipacaoNaOferta> porOferta = pessoas
            .SelectMany(pessoa => ParticipacoesDaPessoa.Calcular(regras, pessoa))
            .ToLookup(static participacao => participacao.OfertaCursoOrigemId);
        ExigirOfertasDoProcesso(regras, porOferta);
        return [.. regras.Vagas.DistribuicaoVagas.Select(oferta => Ordenar(regras, oferta, [.. porOferta[oferta.OfertaCursoOrigemId]]))];
    }

    // Sem esta conferência, a pessoa que recebe vaga na 1ª opção teria a 2ª ignorada sem aviso.
    private static void ExigirOpcoesDoProcesso(OpcoesDeCursoDoProcesso opcoes, IReadOnlyCollection<PessoaNoCalculo> pessoas)
    {
        if (opcoes.Numero == 1 && pessoas.FirstOrDefault(static pessoa => pessoa.Dados.Opcoes.Segunda is not null) is { } aMais)
            throw new InvalidOperationException($"{aMais.Dados}: a inscrição tem duas opções de curso, e o processo admite uma.");
    }

    private static void ExigirOfertasDoProcesso(RegrasDaClassificacaoDoProcesso regras, ILookup<Guid, ParticipacaoNaOferta> porOferta)
    {
        HashSet<Guid> doProcesso = [.. regras.Vagas.DistribuicaoVagas.Select(static oferta => oferta.OfertaCursoOrigemId)];
        if (porOferta.FirstOrDefault(oferta => !doProcesso.Contains(oferta.Key)) is { } alheia)
            throw new InvalidOperationException($"{alheia.First().Inscricao}: a oferta {alheia.Key} não está na versão publicada.");
    }

    // Sem a nota de alguém, a ordem do curso seria falsa: ele fica sem ordem, e os demais são ordenados para que todas as faltas apareçam.
    private static OfertaOrdenada Ordenar(
        RegrasDaClassificacaoDoProcesso regras, ConfiguracaoDistribuicaoVagas oferta, IReadOnlyList<ParticipacaoNaOferta> participacoes) =>
        new(oferta, participacoes, participacoes.Any(static participacao => participacao.NotaAusente) ? null : ClassificacaoNaOferta.Ordenar(regras, participacoes));

    private static ClassificacaoImpedida? Impedimento(IReadOnlyList<OfertaOrdenada> ofertas)
    {
        NotaAusente[] notas = [.. ofertas.SelectMany(static oferta => oferta.Participacoes
            .Where(static participacao => participacao.NotaAusente)
            .OrderBy(static participacao => participacao.Inscricao.NumeroInscricao, StringComparer.Ordinal)
            .Select(static participacao => new NotaAusente(participacao.Inscricao.InscricaoId, participacao.OfertaCursoOrigemId)))];
        DesempateImpedido[] desempates = [.. ofertas
            .Where(static oferta => oferta.Ordem is OrdemImpedida)
            .Select(static oferta => new DesempateImpedido(oferta.Oferta.OfertaCursoOrigemId, ((OrdemImpedida)oferta.Ordem!).Faltas))];
        return notas.Length + desempates.Length > 0 ? new(notas, desempates, []) : null;
    }

    private static ResultadoDaClassificacao Classificar(RegrasDaClassificacaoDoProcesso regras, IReadOnlyList<OfertaOrdenada> ofertas)
    {
        OcupacaoApurada[] ocupacoes = PreencherPelaSegundaOpcao(regras, ofertas, [.. ofertas.Select(oferta =>
            ClassificacaoNaOferta.OcuparPelaPrimeiraOpcao(regras, oferta.Oferta, oferta.Participacoes, (OrdemCalculada)oferta.Ordem!))]);
        ClassificacaoDaOferta[] classificadas = [.. ofertas.Zip(ocupacoes, (oferta, ocupacao) =>
            ClassificacaoNaOferta.Classificar(regras, oferta.Oferta, oferta.Participacoes, (OrdemCalculada)oferta.Ordem!, ocupacao))];
        return ocupacoes.Any(static ocupacao => ocupacao.Disputa is not null)
            ? new ClassificacaoInterrompidaPorEmpate(classificadas)
            : ComListasDeEspera(regras, ofertas, classificadas);
    }

    // Só depois da 1ª opção de todos os cursos, e só se nenhum parou: quem perder a disputa de um curso pode ter outro como 2ª opção. Entre
    // os cursos a ordem não importa, porque cada pessoa tem uma única 2ª opção.
    private static OcupacaoApurada[] PreencherPelaSegundaOpcao(
        RegrasDaClassificacaoDoProcesso regras, IReadOnlyList<OfertaOrdenada> ofertas, IReadOnlyList<OcupacaoApurada> daPrimeira)
    {
        HashSet<Guid> comVaga = ComVaga(daPrimeira.SelectMany(static ocupacao => ocupacao.Preenchidas));
        bool haDisputa = daPrimeira.Any(static ocupacao => ocupacao.Disputa is not null);
        return [.. ofertas.Zip(daPrimeira, (oferta, ocupacao) =>
            !ClassificacaoNaOferta.DeSegundaOpcaoSemVaga(oferta.Participacoes, comVaga).Any() ? ocupacao
            : haDisputa ? ocupacao.ComASobraNaoCalculada()
            : ClassificacaoNaOferta.OcuparPelaSegundaOpcao(regras, oferta.Oferta, oferta.Participacoes, (OrdemCalculada)oferta.Ordem!, ocupacao, comVaga))];
    }

    // Só depois das vagas de todos os cursos: quem tem vaga em qualquer um deles não espera em nenhum.
    private static ResultadoDaClassificacao ComListasDeEspera(
        RegrasDaClassificacaoDoProcesso regras, IReadOnlyList<OfertaOrdenada> ofertas, IReadOnlyList<ClassificacaoDaOferta> classificadas)
    {
        HashSet<Guid> comVaga = ComVaga(classificadas.SelectMany(static oferta => oferta.Preenchidas));
        ResultadoDaListaDeEspera[] listas = [.. ofertas.Select(oferta => ClassificacaoNaOferta.MontarListaDeEspera(
            regras, oferta.Oferta.OfertaCursoOrigemId, oferta.Participacoes, (OrdemCalculada)oferta.Ordem!, comVaga))];
        Guid[] semCurso = [.. listas.OfType<ListaDeEsperaImpedida>().SelectMany(static lista => lista.SemCursoDefinido).Distinct()];
        return semCurso.Length > 0
            ? new ClassificacaoImpedida([], [], semCurso)
            : new ClassificacaoConcluida(classificadas, [.. listas.Cast<ListaDeEsperaMontada>()]);
    }

    private static HashSet<Guid> ComVaga(IEnumerable<VagaPreenchida> preenchidas) => [.. preenchidas.Select(static vaga => vaga.InscricaoId)];

    /// <summary>Um curso com as participações dele e a ordem, nula quando falta a nota de alguma pessoa.</summary>
    private sealed record OfertaOrdenada(ConfiguracaoDistribuicaoVagas Oferta, IReadOnlyList<ParticipacaoNaOferta> Participacoes, OrdemDaOferta? Ordem);
}
