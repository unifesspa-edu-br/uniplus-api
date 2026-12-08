namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

public sealed class RetificacaoTodasAsTrocasTests
{
    [Fact]
    public async Task Retificar_HistoricoComDoisEixosTrocados_DevolveAmbosENaoGrava()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        await DivergirHistoricoAsync(cenario);
        (Result resultado, IEnumerable<object> eventos) = await cenario.RetificarAsync();
        string campo = $"/formularios/0/itens/{FormularioDeTeste.IndiceDoItemDaInscricao(cenario.Processo, Dado)}";

        resultado.Errors.Select(static erro => (erro.Field, erro.Error)).Should().Equal(
            (campo, new TrocaDeEixo(Dado, "hipótese legal", "EXECUCAO_POLITICAS_PUBLICAS").ParaErro()),
            (campo, new TrocaDeEixo(Dado, "finalidade do tratamento", "Finalidade histórica.").ParaErro()));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static async Task DivergirHistoricoAsync(CenarioDeRetificacaoPublicada cenario)
    {
        VersaoConfiguracao versao = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id, CancellationToken.None))!;
        EnvelopeReidratado vigente = cenario.Servicos.Codecs.Reidratar(versao).Value!;
        ProcessoSeletivo antigo = ProcessoSeletivoConformeBuilder.Criar("Processo de teste");
        DadoColetado item = DadoColetadoDeTeste.Como(Item(TipoDeCampo.SimOuNao))
            .ComProtecao("EXECUCAO_POLITICAS_PUBLICAS", "Finalidade histórica.").Construir();
        antigo.DefinirItens([item]).IsSuccess.Should().BeTrue();
        EnvelopeReidratado historico = new(VersoesPublicadasDeTeste.DoProcesso(antigo), vigente.Dados, vigente.HashDocumento,
            vigente.FusoHorario, null, null, new DadosDeCatalogoDaConfiguracaoPublicada(vigente.DadosDeCatalogo.MetadadosDadosCongelados));
        cenario.Servicos.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(historico));
    }
}
