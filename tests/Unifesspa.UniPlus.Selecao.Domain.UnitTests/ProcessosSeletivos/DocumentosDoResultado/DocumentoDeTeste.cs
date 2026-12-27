namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Cálculos de dois cursos com pessoas fictícias e os dados que o documento pede além deles.</summary>
internal static class DocumentoDeTeste
{
    internal const int Kevin = 100;
    internal const int Erick = 105;
    internal const int Breno = 106;

    internal static readonly Guid CursoA = Identidade(1);
    internal static readonly Guid CursoB = Identidade(2);
    internal static readonly EliminacaoPorParecer Motivo = new("Não atendeu ao edital", ["Item 5.1", "Item 5.2"]);

    private static readonly Dictionary<int, string> Nomes = new()
    {
        [Kevin] = "Kevin Anderson Carvalho",
        [Leandro] = "Leandro Caleb Viana",
        [Fernanda] = "Fernanda Laura Nicole Drumond",
        [Marlene] = "Marlene Márcia Emily Martins",
        [Helena] = "Helena Bianca Sueli Rezende",
        [Erick] = "Erick Isaac Ramos",
        [Breno] = "Breno Lucca Samuel Novaes",
    };

    /// <summary>A avaliação dos cálculos de teste: o corte de 400 na Redação e, depois dele, a falta em dia de prova.</summary>
    internal static AvaliacaoDeclarada CorteEFalta => Avaliacao(Corte, Falta);

    internal static VagasDeclaradas Vagas(int opcoes, params Linha[] linhas) => Cursos(opcoes, linhas, CursoA, CursoB);

    internal static ClassificacaoConcluida Calcular(VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(CorteEFalta.Para(vagas), vagas), pessoas) switch
        {
            ClassificacaoConcluida concluida => concluida,
            var outro => throw new InvalidOperationException($"O teste espera um cálculo que chega ao fim, e não {outro.GetType().Name}."),
        };

    internal static ClassificacaoConcluida EliminadaSoNoCursoB(VagasDeclaradas vagas) =>
        EliminadaSoNoCursoB(vagas, FaltandoARedacao(2024), FaltandoARedacao());

    /// <param name="edicoesNoCursoB">As edições de 2024 e 2025, que só servem no curso A.</param>
    internal static ClassificacaoConcluida EliminadaSoNoCursoB(VagasDeclaradas vagas, params EdicaoDoEnemNaOferta[] edicoesNoCursoB) => Calcular(
        vagas,
        Pessoa(Fernanda, ComNota(700m, 2024), ComNota(700m)).Escolhendo((CursoA, [ComNota(700m, 2024), ComNota(700m)]), (CursoB, edicoesNoCursoB)));

    internal static ClassificacaoConcluida SemListas(this ClassificacaoConcluida resultado) => resultado with
    {
        ListasDeEspera = [.. resultado.ListasDeEspera.Select(static lista => lista with { Modalidades = [] })],
    };

    internal static ClassificacaoConcluida NaListaDe(this ClassificacaoConcluida resultado, Guid curso, int pessoa) => resultado with
    {
        ListasDeEspera = [.. resultado.ListasDeEspera.Select(lista => lista.OfertaCursoOrigemId != curso
            ? lista
            : new ListaDeEsperaMontada(curso, [new("AC", [new(1, Identidade(pessoa), null)])]))],
    };

    internal static DadosDoDocumentoDoResultado Dados(ClassificacaoConcluida resultado, VagasDeclaradas vagas, FormaDoNomePublico? forma = null)
    {
        CalculoDaClassificacao calculo = ApoioDoCalculoDaClassificacao.Registrar(resultado);
        return new(calculo, vagas, CorteEFalta, forma ?? new NomeCompleto(), Inscricoes(calculo));
    }

    internal static DadosDoDocumentoDoResultado Alterando(
        this DadosDoDocumentoDoResultado dados, int pessoa, Func<InscricaoNoDocumento, InscricaoNoDocumento> alteracao) => dados with
        {
            Inscricoes = [.. dados.Inscricoes.Select(inscricao => inscricao.InscricaoId == Identidade(pessoa) ? alteracao(inscricao) : inscricao)],
        };

    internal static InscricaoNoDocumento[] Inscricoes(CalculoDaClassificacao calculo) =>
        [.. calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes).GroupBy(static participacao => participacao.InscricaoId).Select(Inscricao)];

    internal static ConteudoDoDocumentoDoResultado Montar(ClassificacaoConcluida resultado, VagasDeclaradas vagas, FormaDoNomePublico? forma = null) =>
        ConteudoDoDocumentoDoResultado.Montar(Dados(resultado, vagas, forma));

    internal static IReadOnlyList<LinhaDaClassificacao> Classificacao(this ConteudoDoDocumentoDoResultado documento, Guid curso) =>
        documento.Classificacao.Should().ContainSingle(item => item.OfertaCursoOrigemId == curso).Which.Linhas;

    internal static IReadOnlyList<LinhaDaListaDeEspera> ListaDeEspera(this ConteudoDoDocumentoDoResultado documento, Guid curso) =>
        documento.ListaDeEspera.Should().ContainSingle(item => item.OfertaCursoOrigemId == curso).Which.Linhas;

    private static InscricaoNoDocumento Inscricao(IGrouping<Guid, ParticipacaoNoCalculo> participacoes)
    {
        int pessoa = Numero(participacoes.Key);
        bool eliminadaEmTodos = participacoes.All(static participacao => participacao.Situacao == SituacaoDaParticipacao.Eliminada);
        return new(participacoes.Key, $"{pessoa:D8}", Nomes[pessoa], eliminadaEmTodos ? Motivo : null);
    }
}
