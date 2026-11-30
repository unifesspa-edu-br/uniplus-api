namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O operador da condição sai com o rótulo do catálogo no sentido da quantidade de valores do dado: o processo em rascunho
/// lê o catálogo vivo, o publicado lê só a versão que congelou.
/// </summary>
public sealed class OperadorDasCondicoesNaLeituraDoProcessoTests
{
    [Theory(DisplayName = "O rótulo do operador sai do catálogo, no sentido da quantidade de valores do dado")]
    [InlineData(Operador.Igual, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.Diferente, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.AlgumDe, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.NenhumDe, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.MaiorIgual, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.MenorIgual, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.Igual, QuantidadeDeValores.VariosValores)]
    [InlineData(Operador.Diferente, QuantidadeDeValores.VariosValores)]
    [InlineData(Operador.AlgumDe, QuantidadeDeValores.VariosValores)]
    [InlineData(Operador.NenhumDe, QuantidadeDeValores.VariosValores)]
    public void Operador_ParDoCatalogo_DevolveORotuloDoCatalogo(Operador operador, QuantidadeDeValores quantidade)
    {
        QuantidadesDosDadosCitados quantidades = QuantidadesDeTeste.De(("DADO", quantidade));

        CodigoComRotulo<Operador> resposta = quantidades.Operador("DADO", operador);

        resposta.Should().Be(OperadoresDoDado.ComRotulo(operador, quantidade));
        resposta.Rotulo.Should().Be(OperadoresDoDado.Rotulo(operador, quantidade));
    }

    [Fact(DisplayName = "O processo publicado lê a quantidade da versão congelada, não do catálogo vivo")]
    public void DaVersao_DadoDeVariosValoresNaVersao_MantemVariosValores()
    {
        EnvelopeReidratado envelope = EnvelopeComModalidadeDeVariosValores();

        QuantidadesDosDadosCitados quantidades = QuantidadesDosDadosDoProcesso.DaVersao(envelope);

        quantidades.Operador("MODALIDADE", Operador.Igual).Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.VariosValores));
    }

    [Fact(DisplayName = "Com versão vigente, a leitura não consulta o catálogo vivo, que hoje diz um só valor")]
    public async Task DoProcessoAsync_ComVersaoVigente_NaoLeOCatalogo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — Operador publicado");
        EnvelopeReidratado envelope = EnvelopeComModalidadeDeVariosValores();
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        PublicarNoRepositorio(processo, envelope, repositorio, codecs);
        IDadoCandidatoReader catalogoVivo = QuantidadesDeTeste.LeitorDoCatalogo(("MODALIDADE", QuantidadeDeValores.ValorUnico));

        Result<QuantidadesDosDadosCitados> resultado = await QuantidadesDosDadosDoProcesso.DoProcessoAsync(
            processo, repositorio, catalogoVivo, codecs, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Operador("MODALIDADE", Operador.Igual).Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.VariosValores));
        await catalogoVivo.DidNotReceive().ListarQuantidadesPorCodigoAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O desempate sem operador sai sem a propriedade operador")]
    public void Serializar_DesempateSemOperador_OmiteOOperador()
    {
        ParametrosDoCriterioDesempateDto parametros = new(null, 60, null, null, null, null);

        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(parametros, JsonSerializerOptions.Web));

        json.RootElement.TryGetProperty("operador", out _).Should().BeFalse();
    }

    private static EnvelopeReidratado EnvelopeComModalidadeDeVariosValores() =>
        ComprovanteDeTeste.Envelope(derivados: new Dictionary<string, DadoDerivadoCongelado>
        {
            ["MODALIDADE"] = new("MODALIDADE", "Modalidade", "Descrição", "SISTEMA", TipoDoDado.Texto,
                QuantidadeDeValores.VariosValores, "PESSOAL", "BASE", "Finalidade"),
        });

    private static void PublicarNoRepositorio(
        ProcessoSeletivo processo, EnvelopeReidratado envelope, IProcessoSeletivoRepository repositorio, IRegistroCodecsEnvelope codecs)
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            processo.Id, new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", DateTimeOffset.UnixEpoch);
        repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(versao);
        codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(envelope));
    }
}
