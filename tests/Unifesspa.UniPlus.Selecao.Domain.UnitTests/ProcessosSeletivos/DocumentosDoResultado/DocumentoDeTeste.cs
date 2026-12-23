namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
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
    internal static readonly MotivoDoParecer Motivo = new("Não atendeu ao edital", ["Item 5.1", "Item 5.2"]);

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

    internal static VagasDeclaradas Vagas(int opcoes, params Linha[] linhas) => Cursos(opcoes, linhas, CursoA, CursoB);

    /// <summary>
    /// Com mais de uma opção, o cálculo ainda não monta listas: o resultado sai com as vagas que ele preencheu e listas vazias.
    /// </summary>
    internal static ClassificacaoConcluida Calcular(VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta), vagas), pessoas) switch
        {
            ClassificacaoConcluida concluida => concluida,
            ClassificacaoSemPreenchimentoPelaSegundaOpcao semASegunda => new(
                semASegunda.Ofertas, [.. semASegunda.Ofertas.Select(static oferta => new ListaDeEsperaMontada(oferta.OfertaCursoOrigemId, []))]),
            var outro => throw new InvalidOperationException($"O teste espera um cálculo que chega ao fim, e não {outro.GetType().Name}."),
        };

    internal static ClassificacaoConcluida EliminadaSoNoCursoB(VagasDeclaradas vagas) => Calcular(
        vagas,
        Pessoa(Fernanda, ComNota(700m, 2024), ComNota(700m)).Escolhendo(
            (CursoA, [ComNota(700m, 2024), ComNota(700m)]), (CursoB, [FaltandoARedacao(2024), FaltandoARedacao()])));

    internal static ClassificacaoConcluida SemListas(this ClassificacaoConcluida resultado) => resultado with
    {
        ListasDeEspera = [.. resultado.ListasDeEspera.Select(static lista => lista with { Modalidades = [] })],
    };

    internal static ClassificacaoConcluida ComVagaEm(this ClassificacaoConcluida resultado, Guid curso, int pessoa) => resultado with
    {
        Ofertas = [.. resultado.Ofertas.Select(oferta => oferta.OfertaCursoOrigemId != curso ? oferta : oferta with
        {
            Preenchidas = [.. oferta.Preenchidas, new VagaPreenchida(oferta.Preenchidas.Count + 1, Identidade(pessoa), "AC", "AC")],
        })],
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
        return new(calculo, vagas, forma ?? new NomeCompleto(), Inscricoes(calculo));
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
