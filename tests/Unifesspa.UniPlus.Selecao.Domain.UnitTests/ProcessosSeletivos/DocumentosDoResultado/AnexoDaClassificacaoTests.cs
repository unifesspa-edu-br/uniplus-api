namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static DocumentoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;

public sealed class AnexoDaClassificacaoTests
{
    private static readonly VagasDeclaradas UmaOpcao = Vagas(1, new("AC", 1), new("LI_EP", 1));

    private static ClassificacaoConcluida ComEliminadas() => Calcular(
        UmaOpcao,
        Pessoa(Leandro, ComNota(800m)).Escolhendo(CursoA),
        Pessoa(Fernanda, ComNota(700m)).Concorrendo("AC LI_EP").Escolhendo(CursoA),
        Pessoa(Marlene, ComNota(600m)).Concorrendo("AC LI_EP").Escolhendo(CursoA),
        Pessoa(Helena, FaltandoARedacao()).Escolhendo(CursoA),
        Pessoa(Kevin, FaltandoARedacao()).Escolhendo(CursoA));

    [Fact(DisplayName = "Cada linha traz posição, número, nome, nota e situação, e as eliminadas vêm ao fim por número de inscrição")]
    public void Montar_UmCurso_TrazAsLinhasNaOrdemDoCalculo() =>
        Montar(ComEliminadas(), UmaOpcao).Classificacao(CursoA)
            .Select(static l => (l.Posicao, l.Pessoa.NumeroInscricao, l.Pessoa.Nome, l.NotaFinal, l.Situacao)).Should().Equal(
                (1, "00000101", "Leandro Caleb Viana", 800m, SituacaoNoDocumento.ClassificadaEmVaga),
                (2, "00000102", "Fernanda Laura Nicole Drumond", 700m, SituacaoNoDocumento.ClassificadaEmVaga),
                (3, "00000103", "Marlene Márcia Emily Martins", 600m, SituacaoNoDocumento.EmListaDeEspera),
                (null, "00000100", "Kevin Anderson Carvalho", null, SituacaoNoDocumento.Eliminada),
                (null, "00000104", "Helena Bianca Sueli Rezende", null, SituacaoNoDocumento.Eliminada));

    [Fact(DisplayName = "A ordem não depende da ordem em que as coleções do cálculo e as inscrições chegam")]
    public void Montar_ColecoesInvertidas_MesmoDocumento()
    {
        DadosDoDocumentoDoResultado invertidos = Dados(Invertido(ComEliminadas()), UmaOpcao);

        ConteudoDoDocumentoDoResultado documento = ConteudoDoDocumentoDoResultado.Montar(invertidos with { Inscricoes = [.. invertidos.Inscricoes.Reverse()] });

        documento.Should().BeEquivalentTo(
            Montar(ComEliminadas(), UmaOpcao), static opcoes => opcoes.WithStrictOrdering().PreferringRuntimeMemberTypes());
    }

    [Fact(DisplayName = "Os cursos saem na ordem da versão publicada, com o nome da oferta, e o curso sem ninguém aparece vazio")]
    public void Montar_CursoSemInscricao_ApareceVazio()
    {
        ConteudoDoDocumentoDoResultado documento = Montar(ComEliminadas(), UmaOpcao);

        documento.Classificacao.Select(static c => (c.OfertaCursoOrigemId, c.Curso.CursoNome)).Should().Equal((CursoA, "Medicina"), (CursoB, "Medicina"));
        documento.ListaDeEspera.Select(static c => c.OfertaCursoOrigemId).Should().Equal(CursoA, CursoB);
        documento.Classificacao(CursoB).Should().BeEmpty();
        documento.ListaDeEspera(CursoB).Should().BeEmpty();
    }

    [Fact(DisplayName = "A vaga remanejada traz a modalidade da vaga e a utilizada, cada uma com código e nome")]
    public void Montar_VagaRemanejada_TrazAsDuasModalidades()
    {
        VagasDeclaradas vagas = Vagas(1, new("AC", 1), new("LI_EP", 0), new Linha("LB_Q", 1, "LI_EP", "AC"));
        ClassificacaoConcluida resultado = Calcular(
            vagas, Pessoa(Leandro, ComNota(800m)).Escolhendo(CursoA), Pessoa(Fernanda, ComNota(700m)).Concorrendo("AC LI_EP").Escolhendo(CursoA));

        VagaNoDocumento? vaga = Montar(resultado, vagas).Classificacao(CursoA)[1].Vaga;

        vaga.Should().Be(new VagaNoDocumento(Texto(vagas, "LB_Q"), Texto(vagas, "LI_EP")));
        vaga!.ModalidadeDaVaga.Should().StartWith("LB_Q — ");
    }

    [Fact(DisplayName = "Quem tem vaga na 1ª opção aparece como classificado em outro curso no curso da 2ª opção")]
    public void Montar_VagaNaPrimeiraOpcao_ClassificadaEmOutroCursoNaSegunda()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        ConteudoDoDocumentoDoResultado documento = Montar(Calcular(vagas, Pessoa(Leandro, ComNota(800m)).Escolhendo(CursoA, CursoB)), vagas);

        documento.Classificacao(CursoA).Single().Situacao.Should().Be(SituacaoNoDocumento.ClassificadaEmVaga);
        documento.Classificacao(CursoB).Single().Situacao.Should().Be(SituacaoNoDocumento.ClassificadaEmOutroCurso);
        documento.Classificacao(CursoB).Single().Vaga.Should().BeNull();
    }

    [Fact(DisplayName = "Quem tem vaga na 2ª opção aparece como classificado em outro curso no curso da 1ª opção")]
    public void Montar_VagaNaSegundaOpcao_ClassificadaEmOutroCursoNaPrimeira()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        ConteudoDoDocumentoDoResultado documento = Montar(DuasPessoasUmaVaga(vagas), vagas);

        documento.Classificacao(CursoA)[1].Situacao.Should().Be(SituacaoNoDocumento.ClassificadaEmOutroCurso);
        documento.Classificacao(CursoB).Single().Situacao.Should().Be(SituacaoNoDocumento.ClassificadaEmVaga);
    }

    [Fact(DisplayName = "Quem não tem vaga em curso nenhum nem está na lista do curso aparece como não classificado")]
    public void Montar_SemVagaEForaDaLista_NaoClassificada()
    {
        VagasDeclaradas vagas = Vagas(1, new Linha("AC", 1));
        ClassificacaoConcluida resultado = Calcular(
            vagas, Pessoa(Helena, ComNota(800m)).Escolhendo(CursoA), Pessoa(Fernanda, ComNota(700m)).Escolhendo(CursoA));

        ConteudoDoDocumentoDoResultado documento = Montar(resultado.SemListas(), vagas);

        documento.Classificacao(CursoA)[1].Situacao.Should().Be(SituacaoNoDocumento.NaoClassificada);
    }

    [Fact(DisplayName = "Quem espera vaga no curso aparece em lista de espera, mesmo com vaga em outro curso")]
    public void Montar_NaListaDoCursoComVagaEmOutro_EmListaDeEspera()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        ConteudoDoDocumentoDoResultado documento = Montar(DuasPessoasUmaVaga(vagas).NaListaDe(CursoA, Fernanda), vagas);

        documento.Classificacao(CursoA)[1].Situacao.Should().Be(SituacaoNoDocumento.EmListaDeEspera);
    }

    [Fact(DisplayName = "A falta à Redação mostra só a falta na mesma edição")]
    public void Montar_EliminadaEmUmCurso_TrazAsCausasNaOrdemDeApresentacao()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        ConteudoDoDocumentoDoResultado documento = Montar(EliminadaSoNoCursoB(vagas), vagas);

        documento.Classificacao(CursoA).Single().Eliminacao.Should().BeNull();
        documento.Classificacao(CursoB).Single().Situacao.Should().Be(SituacaoNoDocumento.Eliminada);
        documento.Classificacao(CursoB).Single().Eliminacao.Should().BeOfType<CausasDaEliminacaoNoCurso>().Which.Causas.Should().Equal(
            "Faltou em pelo menos um dia de prova do ENEM.");
    }

    [Fact(DisplayName = "A falta em 2024 e a Redação abaixo do mínimo em 2025 mostram as duas causas")]
    public void Montar_FaltaECorteEmEdicoesDiferentes_TrazAsDuasCausas()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        CausasNoCursoB(Dados(EliminadaSoNoCursoB(vagas, FaltandoARedacao(2024), ComRedacao(380m, 900m, 2025)), vagas))
            .Should().Equal("Faltou em pelo menos um dia de prova do ENEM.", "Obteve pontuação inferior a 400 na Redação do ENEM.");
    }

    [Fact(DisplayName = "A edição sem resultado não aparece quando outra tem resultado")]
    public void Montar_EdicaoSemResultadoEOutraEliminada_MostraACausaDaEliminacao()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));

        CausasNoCursoB(Dados(EliminadaSoNoCursoB(vagas, SemResultado(2024), ComRedacao(380m, 900m)), vagas))
            .Should().Equal("Obteve pontuação inferior a 400 na Redação do ENEM.").And.NotContain(static causa => causa.Contains("380"));
    }

    [Fact(DisplayName = "A eliminada em todos os cursos traz em cada um o motivo e os itens do parecer")]
    public void Montar_EliminadaEmTodos_TrazOMotivoDoParecer()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));
        ClassificacaoConcluida resultado = Calcular(vagas, Pessoa(Fernanda, FaltandoARedacao()).Escolhendo(CursoA, CursoB));

        ConteudoDoDocumentoDoResultado documento = Montar(resultado, vagas);

        documento.Classificacao(CursoA).Single().Eliminacao.Should().BeSameAs(Motivo);
        documento.Classificacao(CursoB).Single().Eliminacao.Should().BeSameAs(Motivo);
    }

    [Fact(DisplayName = "A eliminada em todos os cursos sem parecer sobre o cálculo sai com as causas que ele apurou")]
    public void Montar_EliminadaEmTodosSemParecer_TrazAsCausasDoCalculo()
    {
        VagasDeclaradas vagas = Vagas(2, new Linha("AC", 1));
        DadosDoDocumentoDoResultado dados = Dados(Calcular(vagas, Pessoa(Fernanda, FaltandoARedacao()).Escolhendo(CursoB)), vagas)
            .Alterando(Fernanda, static inscricao => inscricao with { Motivo = null });

        CausasNoCursoB(dados).Should().NotBeEmpty();
    }

    [Fact(DisplayName = "Hoje as cinco situações entram no Anexo I")]
    public void SituacoesDoAnexoDaClassificacao_Hoje_Todas() => ConteudoDoDocumentoDoResultado.SituacoesDoAnexoDaClassificacao.Should().Equal(
        SituacaoNoDocumento.ClassificadaEmVaga, SituacaoNoDocumento.EmListaDeEspera, SituacaoNoDocumento.ClassificadaEmOutroCurso,
        SituacaoNoDocumento.NaoClassificada, SituacaoNoDocumento.Eliminada);

    private static IReadOnlyList<string> CausasNoCursoB(DadosDoDocumentoDoResultado dados) =>
        ConteudoDoDocumentoDoResultado.Montar(dados).Classificacao(CursoB).Single().Eliminacao.Should().BeOfType<CausasDaEliminacaoNoCurso>().Which.Causas;

    // Helena fica com a única vaga do curso A, e Fernanda escolheu os cursos A e B.
    private static ClassificacaoConcluida DuasPessoasUmaVaga(VagasDeclaradas vagas) => Calcular(
        vagas, Pessoa(Helena, ComNota(800m)).Escolhendo(CursoA), Pessoa(Fernanda, ComNota(700m)).Escolhendo(CursoA, CursoB));

    private static string Texto(VagasDeclaradas vagas, string codigo) =>
        vagas.DistribuicaoVagas[0].Modalidades.Single(modalidade => modalidade.Codigo == codigo).CodigoENome;

    private static ClassificacaoConcluida Invertido(ClassificacaoConcluida resultado) => new(
        [.. resultado.Ofertas.Reverse().Select(static oferta => oferta with { Participacoes = [.. oferta.Participacoes.Reverse()] })],
        [.. resultado.ListasDeEspera.Reverse().Select(static lista => lista with { Modalidades = [.. lista.Modalidades.Reverse()] })]);
}
