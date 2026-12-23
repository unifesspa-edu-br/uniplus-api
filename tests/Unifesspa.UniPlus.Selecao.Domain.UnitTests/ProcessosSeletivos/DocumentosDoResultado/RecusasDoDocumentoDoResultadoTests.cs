namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static DocumentoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;

/// <summary>O documento só sai quando tudo o que o cálculo traz tem o dado correspondente; a recusa nunca leva dado da pessoa.</summary>
public sealed class RecusasDoDocumentoDoResultadoTests
{
    private static readonly VagasDeclaradas DuasModalidades = Vagas(1, new("AC", 1), new("LI_EP", 1));

    private static ClassificacaoConcluida Resultado() => Calcular(
        DuasModalidades,
        Pessoa(Leandro, ComNota(800m)).Escolhendo(CursoA),
        Pessoa(Fernanda, ComNota(700m)).Concorrendo("AC LI_EP").Escolhendo(CursoA),
        Pessoa(Marlene, ComNota(600m)).Concorrendo("AC LI_EP").Escolhendo(CursoA),
        Pessoa(Helena, FaltandoARedacao()).Escolhendo(CursoA));

    private static DadosDoDocumentoDoResultado Completos() => Dados(Resultado(), DuasModalidades);

    [Fact(DisplayName = "O cálculo que não chegou ao fim não dá documento")]
    public void Montar_CalculoInterrompido_Recusa()
    {
        DadosDoDocumentoDoResultado dados = Completos() with { Calculo = ApoioDoCalculoDaClassificacao.Registrar(ApoioDoCalculoDaClassificacao.Interrompida()) };

        Recusa(dados, "*chegou ao fim*");
    }

    [Theory(DisplayName = "Os cursos das vagas informadas têm de ser os do cálculo, sem falta nem sobra")]
    [InlineData(1)]
    [InlineData(3)]
    public void Montar_CursosDiferentes_Recusa(int quantidade)
    {
        Guid[] cursos = [CursoA, CursoB, Guid.CreateVersion7()];
        VagasDeclaradas outras = VagasDosCursos(cursos[..quantidade]);

        Recusa(Completos() with { Vagas = outras }, "*cursos do cálculo*");
    }

    [Fact(DisplayName = "A inscrição do cálculo sem dados informados impede o documento")]
    public void Montar_InscricaoAusente_Recusa()
    {
        DadosDoDocumentoDoResultado dados = Completos();

        Recusa(dados with { Inscricoes = [.. dados.Inscricoes.Skip(1)] }, "*Faltam os dados da inscrição*");
    }

    [Fact(DisplayName = "A inscrição sem número impede o documento")]
    public void Montar_SemNumero_Recusa() =>
        Recusa(Completos().Alterando(Leandro, static i => i with { NumeroInscricao = " " }), "*Faltam os dados da inscrição*");

    [Theory(DisplayName = "O nome que seria publicado e não veio impede o documento")]
    [InlineData(null)]
    [InlineData("  ")]
    public void Montar_SemNomeAPublicar_Recusa(string? nome) =>
        Recusa(Completos().Alterando(Leandro, i => i with { NomeDeExibicao = nome }), "*nome de exibição*");

    [Fact(DisplayName = "Sem nome publicado, a inscrição sem nome é aceita")]
    public void Montar_SemNomePublicado_DispensaONome()
    {
        DadosDoDocumentoDoResultado dados = Completos().Alterando(Leandro, static i => i with { NomeDeExibicao = null }) with { FormaDoNome = new SemNome() };

        ConteudoDoDocumentoDoResultado.Montar(dados).Classificacao(CursoA).Should().HaveCount(4);
    }

    [Fact(DisplayName = "Quem foi eliminado em todos os cursos exige o motivo do parecer")]
    public void Montar_EliminadaSemMotivo_Recusa() =>
        Recusa(Completos().Alterando(Helena, static i => i with { Motivo = null }), "*motivo do parecer*");

    [Fact(DisplayName = "Quem não foi eliminado não tem motivo do parecer")]
    public void Montar_MotivoDeQuemNaoFoiEliminada_Recusa() =>
        Recusa(Completos().Alterando(Leandro, static i => i with { Motivo = Motivo }), "*motivo do parecer*");

    [Fact(DisplayName = "Quem foi eliminado só num curso não tem motivo do parecer")]
    public void Montar_MotivoDeQuemFoiEliminadaEmUmCurso_Recusa()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        Recusa(Dados(EliminadaSoNoCursoB(vagas), vagas).Alterando(Fernanda, static i => i with { Motivo = Motivo }), "*motivo do parecer*");
    }

    [Fact(DisplayName = "A eliminação em um só curso sem regra registrada impede o documento")]
    public void Montar_EliminadaEmUmCursoSemRegra_Recusa()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        Recusa(Dados(SemRegras(EliminadaSoNoCursoB(vagas)), vagas), "*sem regra registrada*");
    }

    [Fact(DisplayName = "A vaga numa modalidade que as vagas informadas não têm impede o documento")]
    public void Montar_ModalidadeAusente_Recusa() =>
        Recusa(Completos() with { Vagas = Vagas(1, new Linha("AC", 2)) }, "*modalidade LI_EP*");

    [Fact(DisplayName = "As vagas sem a ordem de ocupação impedem o documento")]
    public void Montar_SemOrdemDeOcupacao_Recusa()
    {
        VagasDeclaradas semOrdem = new(DuasModalidades.DistribuicaoVagas, DuasModalidades.OpcoesDeCurso, false, null, null, null, null);

        Recusa(Completos() with { Vagas = semOrdem }, "*ordem de ocupação*");
    }

    private static VagasDeclaradas VagasDosCursos(Guid[] cursos) =>
        ClassificacaoDasInscricoes.ProcessosDeTeste.Cursos(1, [new("AC", 1), new("LI_EP", 1)], cursos);

    private static ClassificacaoConcluida SemRegras(ClassificacaoConcluida resultado) => resultado with
    {
        Ofertas = [.. resultado.Ofertas.Select(static oferta => oferta with
        {
            Participacoes = [.. oferta.Participacoes.Select(static participacao => participacao with
            {
                Edicoes = new([.. participacao.Edicoes.Comparadas.Select(static edicao => edicao with { Eliminacoes = [] })], participacao.Edicoes.Usada),
            })],
        })],
    };

    private static void Recusa(DadosDoDocumentoDoResultado dados, string mensagem) =>
        FluentActions.Invoking(() => ConteudoDoDocumentoDoResultado.Montar(dados)).Should().Throw<ArgumentException>().WithMessage(mensagem)
            .Which.Message.Should().NotContainAny("Leandro", "Fernanda", "Helena", "00000101", "Não atendeu");
}
