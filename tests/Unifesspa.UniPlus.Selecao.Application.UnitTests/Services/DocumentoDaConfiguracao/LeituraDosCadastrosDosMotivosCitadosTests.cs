namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O catálogo de motivos é lido numa só consulta para o documento inteiro, e o motivo desativado que o catálogo devolve é entregue com a situação dele.</summary>
public sealed class LeituraDosCadastrosDosMotivosCitadosTests
{
    private readonly IMotivoDeDecisaoRepository _motivos = Substitute.For<IMotivoDeDecisaoRepository>();

    private static MotivoDeDecisao Motivo(string tipo, string codigo, SentidoDoMotivo sentido) =>
        MotivoDeDecisao.Criar(new CamposDoMotivo(tipo, codigo, "Descrição de teste", FundamentoIsencao.CadastroUnico.Codigo(), sentido)).Value!;

    [Fact(DisplayName = "Os pares citados vão ao catálogo numa só consulta, e o motivo volta pelo tipo de decisão e pelo código")]
    public async Task ParesCitados_VaoNumaSoConsulta()
    {
        MotivoDeDecisao legivel = Motivo("ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL", SentidoDoMotivo.Favoravel);
        _motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([legivel]);

        IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> lidos = await new LeituraDosCadastrosDosMotivosCitados(_motivos)
            .LerAsync([("DOCUMENTO_LEGIVEL", "ISENCAO_DA_TAXA"), ("RENDA_COMPROVADA", "ISENCAO_DA_TAXA"), ("DOCUMENTO_LEGIVEL", "ANALISE_DOCUMENTAL")], CancellationToken.None);

        lidos.Keys.Should().Equal(("ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL"));
        lidos[("ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL")].Should().Be(new MotivoDoCatalogoCitado(
            legivel.Id, TipoMotivoDeDecisao.IsencaoDaTaxa, "DOCUMENTO_LEGIVEL", "Descrição de teste", FundamentoIsencao.CadastroUnico.Codigo(), SentidoDoMotivo.Favoravel, true));
        await _motivos.Received(1).ListarPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<(string Codigo, string? Complemento)>>(pares => pares.Count == 3), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O motivo desativado no catálogo é entregue como desativado, e não some como se não existisse")]
    public async Task MotivoDesativado_EEntregueComASituacao()
    {
        MotivoDeDecisao legivel = Motivo("ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL", SentidoDoMotivo.Favoravel);
        legivel.Desativar().IsSuccess.Should().BeTrue();
        _motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([legivel]);

        IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> lidos = await new LeituraDosCadastrosDosMotivosCitados(_motivos)
            .LerAsync([("DOCUMENTO_LEGIVEL", "ISENCAO_DA_TAXA")], CancellationToken.None);

        lidos[("ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL")].Ativo.Should().BeFalse();
    }

    [Fact(DisplayName = "O documento sem motivo citado não consulta o catálogo")]
    public async Task SemCitacao_NaoConsultaOCatalogo()
    {
        IReadOnlyDictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> lidos =
            await new LeituraDosCadastrosDosMotivosCitados(_motivos).LerAsync([], CancellationToken.None);

        lidos.Should().BeEmpty();
        await _motivos.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }
}
