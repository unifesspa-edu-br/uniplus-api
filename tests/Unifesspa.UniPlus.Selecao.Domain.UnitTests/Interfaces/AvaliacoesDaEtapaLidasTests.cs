namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Interfaces;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

public sealed class AvaliacoesDaEtapaLidasTests
{
    [Fact]
    public void AplicarPrecedenciaDoRecurso_MesmaInscricaoOfertaEEdicao_ExcluiAvaliacaoEPendencia()
    {
        Guid inscricao = Guid.NewGuid(), oferta = Guid.NewGuid();
        EdicaoDoEnemDaNota edicao = new("2024", 2024);
        AvaliacaoVigente importada = new(inscricao, oferta, "A", edicao, SituacaoDaAvaliacao.Apurada, null, []);
        AvaliacaoVigente recurso = importada with { VeioDeRecurso = true };
        AvaliacoesDaEtapaLidas lidas = new([importada, recurso, recurso], []);
        (IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<PendenciaNoCurso> Pendencias) resultado = lidas.AplicarPrecedenciaDoRecurso([importada], [new(inscricao, oferta, edicao)]);
        resultado.Avaliacoes.Should().Equal(recurso, recurso);
        resultado.Pendencias.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AplicarPrecedenciaDoRecurso_InscricaoOfertaOuEdicaoDiferente_PreservaAvaliacaoEPendencia(int diferenca)
    {
        Guid inscricao = Guid.NewGuid(), oferta = Guid.NewGuid();
        EdicaoDoEnemDaNota edicao = new("2024", 2024);
        AvaliacaoVigente recurso = new(inscricao, oferta, "A", edicao, SituacaoDaAvaliacao.Apurada, null, [], true);
        AvaliacaoVigente outra = recurso with
        {
            InscricaoId = diferenca == 0 ? Guid.NewGuid() : inscricao,
            OfertaCursoId = diferenca == 1 ? Guid.NewGuid() : oferta,
            Edicao = diferenca switch { 2 => new("02024", 2024), 3 => new("2024", 2025), _ => edicao },
            VeioDeRecurso = false
        };
        PendenciaNoCurso pendencia = new(outra.InscricaoId, outra.OfertaCursoId, outra.Edicao);
        (IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<PendenciaNoCurso> Pendencias) resultado = new AvaliacoesDaEtapaLidas([recurso], []).AplicarPrecedenciaDoRecurso([outra], [pendencia]);
        resultado.Avaliacoes.Should().Equal(recurso, outra);
        resultado.Pendencias.Should().Equal(pendencia);
    }

    [Fact]
    public void AplicarPrecedenciaDoRecurso_SemRecurso_PreservaTudoNaOrdem()
    {
        Guid inscricao = Guid.NewGuid(), oferta = Guid.NewGuid();
        EdicaoDoEnemDaNota edicao = new("2024", 2024);
        AvaliacaoVigente avaliacao = new(inscricao, oferta, "A", edicao, SituacaoDaAvaliacao.Apurada, null, []);
        PendenciaNoCurso pendencia = new(inscricao, oferta, edicao);
        (IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<PendenciaNoCurso> Pendencias) resultado = new AvaliacoesDaEtapaLidas([avaliacao], []).AplicarPrecedenciaDoRecurso([avaliacao], [pendencia, pendencia]);
        resultado.Avaliacoes.Should().Equal(avaliacao, avaliacao);
        resultado.Pendencias.Should().Equal(pendencia, pendencia);
    }
}
