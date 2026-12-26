namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Classificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResultadoDaPessoaNaClassificacaoPublicadoTests
{
    [Theory]
    [InlineData(0, SituacaoNoCurso.Classificada, SentidoDoMotivo.Favoravel)]
    [InlineData(4, SituacaoNoCurso.ListaDeEspera, SentidoDoMotivo.Favoravel)]
    [InlineData(5, SituacaoNoCurso.Eliminada, SentidoDoMotivo.Desfavoravel)]
    public void Montar_InscricaoNoCalculo_DevolveSituacaoESentidoGravado(int indice, SituacaoNoCurso situacao, SentidoDoMotivo sentido)
    {
        Guid[] ids = [.. Enumerable.Range(0, 6).Select(static _ => Guid.CreateVersion7())];
        CalculoDaClassificacao calculo = Registrar(ResultadosDaClassificacaoDeTeste.Concluida(ids));
        InscricaoNoCalculo inscricao = calculo.Inscricoes.Single(i => i.InscricaoId == ids[indice]);
        ResultadoDaPessoaNaClassificacao resultado = ResultadoDaPessoaNaClassificacaoPublicado.Montar(calculo, inscricao, null);
        resultado.Sentido.Should().Be(sentido);
        resultado.Cursos.Should().ContainSingle().Which.Situacao.Should().Be(situacao);
        resultado.Parecer.Should().BeNull();
    }

    [Fact]
    public void Montar_CalculoInterrompido_DevolveDisputa()
    {
        Guid[] ids = [.. Enumerable.Range(0, 3).Select(static _ => Guid.CreateVersion7())];
        CalculoDaClassificacao calculo = Registrar(ResultadosDaClassificacaoDeTeste.Interrompida(ids));
        ResultadoDaPessoaNaClassificacao resultado = ResultadoDaPessoaNaClassificacaoPublicado.Montar(calculo, calculo.Inscricoes.Single(i => i.InscricaoId == ids[0]), null);
        resultado.Cursos.Should().ContainSingle().Which.Situacao.Should().Be(SituacaoNoCurso.EmDisputa);
    }

    [Fact]
    public void Montar_InscricaoForaDoCalculo_DevolveAusencias()
    {
        Guid[] ids = [.. Enumerable.Range(0, 6).Select(static _ => Guid.CreateVersion7())];
        CalculoDaClassificacao calculo = Registrar(ResultadosDaClassificacaoDeTeste.Concluida(ids));
        ResultadoDaPessoaNaClassificacao resultado = ResultadoDaPessoaNaClassificacaoPublicado.Montar(calculo, null, null);
        resultado.VersaoConfiguracaoId.Should().Be(calculo.VersaoConfiguracaoId);
        resultado.Cursos.Should().BeEmpty();
        resultado.Parecer.Should().BeNull();
        resultado.Sentido.Should().BeNull();
    }

    [Fact]
    public void Montar_InscricaoSemParticipacao_RecusaInconsistencia()
    {
        Guid[] ids = [.. Enumerable.Range(0, 6).Select(static _ => Guid.CreateVersion7())];
        CalculoDaClassificacao calculo = Registrar(ResultadosDaClassificacaoDeTeste.Concluida(ids));
        CalculoDaClassificacao outro = Registrar(ResultadosDaClassificacaoDeTeste.Concluida(
            [.. Enumerable.Range(0, 6).Select(static _ => Guid.CreateVersion7())]));
        Action montar = () => ResultadoDaPessoaNaClassificacaoPublicado.Montar(calculo, outro.Inscricoes.First(), null);
        montar.Should().Throw<InvalidOperationException>();
    }

    private static CalculoDaClassificacao Registrar(ClassificacaoCalculada resultado) => CalculoDaClassificacao.Registrar(
        OcorrenciaDoItemDoEdital.Criar(Guid.CreateVersion7(), "resultado", 1), 1,
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), new string('b', 64)), resultado,
        new("conta-de-teste", null, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
}
