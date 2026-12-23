namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As linhas dos dois anexos do resultado: a classificação de cada curso (Anexo I) e a lista de espera (Anexo II), montadas do cálculo
/// registrado. Os cursos seguem a ordem da versão publicada.
/// </summary>
public sealed record ConteudoDoDocumentoDoResultado(
    IReadOnlyList<CursoNoAnexo<LinhaDaClassificacao>> Classificacao,
    IReadOnlyList<CursoNoAnexo<LinhaDaListaDeEspera>> ListaDeEspera)
{
    /// <summary>Quem aparece no Anexo I. Mudar esta lista exige aumentar <see cref="VersaoDoModeloDoDocumento"/>.</summary>
    internal static IReadOnlyList<SituacaoNoDocumento> SituacoesDoAnexoDaClassificacao { get; } =
        [SituacaoNoDocumento.ClassificadaEmVaga, SituacaoNoDocumento.EmListaDeEspera, SituacaoNoDocumento.ClassificadaEmOutroCurso, SituacaoNoDocumento.NaoClassificada, SituacaoNoDocumento.Eliminada];

    /// <exception cref="ArgumentException">
    /// O cálculo não chegou ao fim, ou um curso, uma pessoa ou uma modalidade dele não tem o dado correspondente nos demais dados.
    /// </exception>
    public static ConteudoDoDocumentoDoResultado Montar(DadosDoDocumentoDoResultado dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        Dictionary<Guid, OfertaDoCalculo> ofertas = OfertasDosCursos(dados);
        Dictionary<Guid, InscricaoNoDocumento> inscricoes = InscricoesDoCalculo(dados);
        HashSet<Guid> comVaga = ComVagaEmAlgumCurso(ofertas.Values);
        Dictionary<string, int> ordemDeOcupacao = OrdemDeOcupacao(dados.Vagas);
        return new(
            [.. dados.Vagas.DistribuicaoVagas.Select(curso =>
                NoAnexo(curso, ClassificacaoDoCurso(curso, ofertas[curso.OfertaCursoOrigemId], inscricoes, comVaga)))],
            [.. dados.Vagas.DistribuicaoVagas.Select(curso =>
                NoAnexo(curso, ListaDeEsperaDoCurso(curso, ofertas[curso.OfertaCursoOrigemId], inscricoes, ordemDeOcupacao)))]);
    }

    private static HashSet<Guid> ComVagaEmAlgumCurso(IEnumerable<OfertaDoCalculo> ofertas) =>
        [.. ofertas.SelectMany(static oferta => oferta.Participacoes)
            .Where(static participacao => participacao.Vaga is not null)
            .Select(static participacao => participacao.InscricaoId)];

    private static Dictionary<Guid, OfertaDoCalculo> OfertasDosCursos(DadosDoDocumentoDoResultado dados)
    {
        if (dados.Calculo.Situacao != SituacaoDoCalculo.Concluido)
            throw new ArgumentException("O documento só se monta de um cálculo que chegou ao fim.", nameof(dados));
        return dados.Calculo.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId).Order()
            .SequenceEqual(dados.Vagas.DistribuicaoVagas.Select(static curso => curso.OfertaCursoOrigemId).Order())
            ? dados.Calculo.Ofertas.ToDictionary(static oferta => oferta.OfertaCursoOrigemId)
            : throw new ArgumentException("Os cursos do cálculo não são os das vagas informadas.", nameof(dados));
    }

    // Cada inscrição já sai com o nome como será publicado, e os demais passos não veem o nome de exibição.
    private static Dictionary<Guid, InscricaoNoDocumento> InscricoesDoCalculo(DadosDoDocumentoDoResultado dados)
    {
        Dictionary<Guid, InscricaoNoDocumento> informadas = dados.Inscricoes.ToDictionary(static inscricao => inscricao.InscricaoId);
        return dados.Calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes)
            .GroupBy(static participacao => participacao.InscricaoId)
            .ToDictionary(static grupo => grupo.Key, grupo => Conferida(informadas, grupo, dados.FormaDoNome));
    }

    private static InscricaoNoDocumento Conferida(
        Dictionary<Guid, InscricaoNoDocumento> informadas, IGrouping<Guid, ParticipacaoNoCalculo> participacoes, FormaDoNomePublico formaDoNome)
    {
        if (!informadas.TryGetValue(participacoes.Key, out InscricaoNoDocumento? inscricao) || string.IsNullOrWhiteSpace(inscricao.NumeroInscricao))
            throw new ArgumentException($"Faltam os dados da inscrição {participacoes.Key}.", nameof(informadas));
        bool eliminadaEmTodos = participacoes.All(static participacao => participacao.Situacao == SituacaoDaParticipacao.Eliminada);
        if (eliminadaEmTodos != (inscricao.Motivo is not null))
            throw new ArgumentException($"A inscrição {participacoes.Key} tem motivo do parecer se, e só se, foi eliminada em todos os cursos.", nameof(informadas));
        return inscricao with { NomeDeExibicao = formaDoNome.NomePublico(inscricao.NomeDeExibicao) };
    }

    private static CursoNoAnexo<TLinha> NoAnexo<TLinha>(ConfiguracaoDistribuicaoVagas curso, IEnumerable<TLinha> linhas) => new(
        curso.OfertaCursoOrigemId,
        curso.OfertaCurso ?? throw new ArgumentException($"A oferta {curso.OfertaCursoOrigemId} não tem a identificação do curso.", nameof(curso)),
        [.. linhas]);

    // A ordem é a do cálculo: por posição e, depois, as pessoas eliminadas por número de inscrição.
    private static IEnumerable<LinhaDaClassificacao> ClassificacaoDoCurso(
        ConfiguracaoDistribuicaoVagas curso, OfertaDoCalculo oferta, Dictionary<Guid, InscricaoNoDocumento> inscricoes, HashSet<Guid> comVaga) =>
        oferta.Participacoes
            .OrderBy(static participacao => participacao.Posicao ?? int.MaxValue)
            .ThenBy(participacao => inscricoes[participacao.InscricaoId].NumeroInscricao, StringComparer.Ordinal)
            .Select(participacao => Linha(curso, participacao, inscricoes[participacao.InscricaoId], Situacao(participacao, comVaga)))
            .Where(static linha => SituacoesDoAnexoDaClassificacao.Contains(linha.Situacao));

    private static SituacaoNoDocumento Situacao(ParticipacaoNoCalculo participacao, HashSet<Guid> comVaga) => participacao switch
    {
        { Situacao: SituacaoDaParticipacao.Eliminada } => SituacaoNoDocumento.Eliminada,
        { Vaga: not null } => SituacaoNoDocumento.ClassificadaEmVaga,
        { Colocacoes.Count: > 0 } => SituacaoNoDocumento.EmListaDeEspera,
        _ when comVaga.Contains(participacao.InscricaoId) => SituacaoNoDocumento.ClassificadaEmOutroCurso,
        _ => SituacaoNoDocumento.NaoClassificada,
    };

    private static LinhaDaClassificacao Linha(
        ConfiguracaoDistribuicaoVagas curso, ParticipacaoNoCalculo participacao, InscricaoNoDocumento inscricao, SituacaoNoDocumento situacao) => new(
        Pessoa(inscricao),
        participacao.Posicao,
        participacao.NotaFinal,
        Vaga(curso, participacao.Vaga),
        situacao,
        situacao == SituacaoNoDocumento.Eliminada ? inscricao.Motivo ?? (ExplicacaoDaEliminacao)RegrasNoCurso(participacao) : null);

    private static IdentificacaoPublica Pessoa(InscricaoNoDocumento inscricao) => new(inscricao.NumeroInscricao, inscricao.NomeDeExibicao);

    private static VagaNoDocumento? Vaga(ConfiguracaoDistribuicaoVagas curso, ClassificadoNaVaga? vaga) =>
        vaga is null ? null : new(Modalidade(curso, vaga.ModalidadeDaVaga), Modalidade(curso, vaga.ModalidadeUtilizada));

    private static string Modalidade(ConfiguracaoDistribuicaoVagas curso, string codigo) =>
        curso.Modalidades.FirstOrDefault(modalidade => string.Equals(modalidade.Codigo, codigo, StringComparison.Ordinal))?.CodigoENome
        ?? throw new ArgumentException($"A modalidade {codigo} não está na oferta {curso.OfertaCursoOrigemId}.", nameof(codigo));

    private static RegrasQueEliminaramNoCurso RegrasNoCurso(ParticipacaoNoCalculo participacao)
    {
        RegraDeEliminacaoNoCurso[] regras = [.. participacao.Edicoes.SelectMany(static edicao => edicao.Eliminacoes)
            .Select(static eliminacao => new RegraDeEliminacaoNoCurso(eliminacao.PosicaoDaRegra, eliminacao.RegraCodigo, eliminacao.RegraVersao))
            .Distinct()
            .OrderBy(static regra => regra.Posicao)];
        return regras.Length > 0
            ? new(regras)
            : throw new ArgumentException($"A inscrição {participacao.InscricaoId} foi eliminada num curso sem regra registrada.", nameof(participacao));
    }

    private static Dictionary<string, int> OrdemDeOcupacao(VagasDeclaradas vagas) =>
        vagas.Preenchimento?.OrdemDeOcupacao.ToDictionary(static item => item.ModalidadeCodigo, static item => item.Posicao, StringComparer.Ordinal)
        ?? throw new ArgumentException("As vagas informadas não têm a ordem de ocupação.", nameof(vagas));

    // Sem nome publicado, as duas primeiras chaves são vazias para todos, e a ordem começa pelo número de inscrição.
    private static IEnumerable<LinhaDaListaDeEspera> ListaDeEsperaDoCurso(
        ConfiguracaoDistribuicaoVagas curso, OfertaDoCalculo oferta, Dictionary<Guid, InscricaoNoDocumento> inscricoes, Dictionary<string, int> ordemDeOcupacao) =>
        oferta.Participacoes.SelectMany(static participacao => participacao.Colocacoes)
            .Select(colocacao => (
                Linha: LinhaDeEspera(curso, colocacao, inscricoes[colocacao.InscricaoId]),
                Ordem: NaOrdem(ordemDeOcupacao, colocacao.Modalidade)))
            .OrderBy(static item => OrdemAlfabetica.Chave(item.Linha.Pessoa.Nome ?? string.Empty), StringComparer.Ordinal)
            .ThenBy(static item => item.Linha.Pessoa.Nome, StringComparer.Ordinal)
            .ThenBy(static item => item.Linha.Pessoa.NumeroInscricao, StringComparer.Ordinal)
            .ThenBy(static item => item.Ordem)
            .Select(static item => item.Linha);

    private static LinhaDaListaDeEspera LinhaDeEspera(
        ConfiguracaoDistribuicaoVagas curso, ColocacaoNaListaDoCalculo colocacao, InscricaoNoDocumento inscricao) =>
        new(Pessoa(inscricao), Modalidade(curso, colocacao.Modalidade), colocacao.Colocacao);

    private static int NaOrdem(Dictionary<string, int> ordemDeOcupacao, string modalidade) => ordemDeOcupacao.TryGetValue(modalidade, out int posicao)
        ? posicao
        : throw new ArgumentException($"A modalidade {modalidade} não está na ordem de ocupação.", nameof(modalidade));
}
