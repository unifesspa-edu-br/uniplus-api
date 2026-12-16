namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class IdentidadesRetiradasNaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AplicarDocumentoDaRetificacao_BancaRetirada_PreservaIdentidadeComVersao(bool naEtapa)
    {
        (ProcessoSeletivo processo, Guid identificador, ChaveLocal chave) = ProcessoComBanca(naEtapa);
        IdentidadeDaBanca identidade = processo.IdentidadesDasBancas.Single(banca => banca.Id == identificador);
        string lugar = naEtapa ? processo.Etapas[0].Chave.Valor : processo.CronogramaFases[0].Chave.Valor;
        PlanoDaRetificacao plano = new(new([], []), null) { NumeroDaVersaoNova = 3, BancasRetiradas = [new(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, lugar, chave, identificador, "/bancas")] };
        processo.AplicarDocumentoDaRetificacao(plano).IsSuccess.Should().BeTrue();
        processo.IdentidadesDasBancas.Should().Contain(identidade);
        identidade.RetiradaNaVersao.Should().Be(3);
        processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
        processo.IdentidadesDasBancas.Should().Contain(identidade);
    }

    private static (ProcessoSeletivo, Guid, ChaveLocal) ProcessoComBanca(bool naEtapa)
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        ChaveLocal chave = ChaveLocal.Criar("banca_retirada").Value;
        BancaRequerida fase = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, chave);
        BancaDaEtapa etapa = BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista, chave);
        if (naEtapa) processo.Etapas[0].IncluirBancas([etapa]);
        else processo.CronogramaFases[0].IncluirBancas([fase]);
        processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
        return (processo, naEtapa ? etapa.Id : fase.Id, chave);
    }
}
