namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EdicoesQueAceitamNotaTests
{
    private static readonly EdicaoDoEnemDaNota Edicao = EdicaoDoEnemDaNota.De("2025");

    [Theory]
    [InlineData(true, true, false, false, true)]
    [InlineData(true, false, false, false, false)]
    [InlineData(true, true, true, false, false)]
    [InlineData(true, true, false, true, true)]
    [InlineData(false, true, false, false, false)]
    public void Aceita_ContextosDaProposta_ConcordaComAConferencia(bool classificacao, bool indicada, bool eliminada, bool parcial, bool aceita)
    {
        JulgamentoDeTeste teste = new(tipo: classificacao ? TipoMotivoDeDecisao.Classificacao : TipoMotivoDeDecisao.AnaliseDocumental);
        ContextoDasNotasDaProposta contexto = Contexto(indicada, eliminada, parcial);
        Result<PropostaDoJulgamento> proposta = teste.Julgamento.Propor(teste.Atuacao(teste.Presidencia), new(Notas()), contexto);
        bool oferecida = EdicoesQueAceitamNota.TipoAceita(teste.Julgamento.TipoDeDecisao) && EdicoesQueAceitamNota.Aceita(contexto, Edicao.Codigo);
        oferecida.Should().Be(aceita);
        proposta.IsSuccess.Should().Be(aceita);
    }

    [Fact]
    public void ExigeCincoAreas_SemAvaliacao_RecusaMenosDeCinco()
    {
        JulgamentoDeTeste teste = new(tipo: TipoMotivoDeDecisao.Classificacao);
        ContextoDasNotasDaProposta contexto = Contexto(true, false, false);
        Result<PropostaDoJulgamento> resultado = teste.Julgamento.Propor(teste.Atuacao(teste.Presidencia), new([Notas()[0]]), contexto);
        EdicoesQueAceitamNota.ExigeCincoAreas(contexto, Edicao.Codigo).Should().BeTrue();
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.AvaliacaoSemCincoAreas);
    }

    [Theory]
    [InlineData(JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota)]
    [InlineData(JulgamentoDeRecursoErrorCodes.ConflitoDoInep)]
    public void Aceita_ComImpedimento_RecusaNaConferencia(string codigo)
    {
        JulgamentoDeTeste teste = new(tipo: TipoMotivoDeDecisao.Classificacao);
        ContextoDasNotasDaProposta contexto = Contexto(true, false, false) with { Impedimento = new(codigo, "Impedimento fictício.") };
        Result<PropostaDoJulgamento> resultado = teste.Julgamento.Propor(teste.Atuacao(teste.Presidencia), new(Notas()), contexto);
        EdicoesQueAceitamNota.Aceita(contexto, Edicao.Codigo).Should().BeFalse();
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(codigo);
    }

    private static ContextoDasNotasDaProposta Contexto(bool indicada, bool eliminada, bool parcial)
    {
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        AvaliacaoParaProposta[] avaliacoes = parcial
            ? [new(Edicao, Guid.NewGuid(), "GRUPO", null, null, pesos, true), new(Edicao, Guid.NewGuid(), "GRUPO", null, null, pesos, false)]
            : [new(Edicao, Guid.NewGuid(), "GRUPO", null, null, pesos, eliminada)];
        return new(indicada ? [Edicao] : [], avaliacoes);
    }

    private static NotaInformadaNaProposta[] Notas() =>
        [.. AreaDoEnem.Todas.Select(a => new NotaInformadaNaProposta(Edicao.Codigo, a, 500m, SituacaoDaProvaNoEnem.Presente))];
}
