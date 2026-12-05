namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class OpcoesDoDocumentoDeIdentificacaoTests
{
    [Fact]
    public async Task Rascunho_ProcessoSemConfiguracao_OfereceSomenteRgECinERecusaCnh()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        await ConferirApresentacaoAsync(processo, ["RG", "CIN"]);
        await ConferirRecusaNoEnvioAsync(processo);
    }

    [Fact]
    public async Task Definir_ProcessoComOutraLista_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        Result resultado = await DefinirNaInscricaoAsync(NovosMocks(processo, processo.Id), processo, [DocumentoAlterado()]);
        resultado.Errors.Should().Contain(e => e.Error.Code == "EstruturaFormulario.DadoBasicoAlterado");
    }

    [Fact]
    public async Task Aplicar_ModeloComOutraLista_UsaOpcoesDoConjunto()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [DocumentoAlterado()]));
        resultado.IsSuccess.Should().BeTrue();
        await ConferirApresentacaoAsync(cenario.Processo, ["RG", "CIN"]);
    }

    private static DadoColetadoInput DocumentoAlterado()
    {
        DadoColetadoInput item = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO");
        return item with { Regras = item.Regras! with { Restricoes = [new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new OpcoesCondicionadasInput(["RG"])])] } };
    }

    private static async Task ConferirApresentacaoAsync(ProcessoSeletivo processo, string[] restantes)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Dados);
        Result<FormularioApresentadoDoProcessoDto> apresentado = await ObterFormularioApresentadoDoRascunhoQueryHandler.Handle(
            new ObterFormularioApresentadoDoRascunhoQuery(processo.Id, FormularioDeTeste.CodigoDaInscricao), repositorio, catalogo, Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>(), new ResolvedorFusoDeTeste(), CancellationToken.None);
        apresentado.IsSuccess.Should().BeTrue(apresentado.Error?.Message);
        Dictionary<string, JsonElement> respostas = new() { ["NACIONALIDADE"] = JsonSerializer.SerializeToElement("NATO") };
        AvaliacaoFormulario avaliacao = apresentado.Value!.Formulario.Regras.Avaliar(EntradaAvaliacaoFormulario.SoComRespostas(respostas)).Value!;
        avaliacao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO").Opcoes!.Codigos.Should().BeEquivalentTo(restantes);
    }

    private static async Task ConferirRecusaNoEnvioAsync(ProcessoSeletivo processo)
    {
        (VersaoConfiguracao, ConfiguracaoPublicada, VersaoTermoEscolhida) versao = FormularioDoEnvioDeTeste.MontarVersaoComItemObrigatorioETermo(ajustar: destino =>
        {
            Result definicao = destino.DefinirItens([.. processo.DadosColetados, CriarApelido(processo)]);
            definicao.IsSuccess.Should().BeTrue(string.Join("; ", definicao.Errors.Select(static e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}")));
        });
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, versao);
        Dictionary<string, JsonElement> respostas = new(cenario.Pedido.Respostas!, StringComparer.Ordinal)
        {
            ["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement("CNH"),
        };
        Result<ReciboDaInscricaoDto> resultado = await cenario.SubmeterAsync(cenario.Pedido with { Respostas = respostas });
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Contain(static e => e.Field == "DOCUMENTO_IDENTIFICACAO" && e.Error.Code == "Inscricao.RespostaInvalida");
    }

    private static DadoColetado CriarApelido(ProcessoSeletivo processo) =>
        DadoColetadoDeTeste.Como(FormularioDoEnvioDeTeste.ItemApelidoObrigatorio())
            .NaOrdem(processo.DadosColetados.Max(static dado => dado.Ordem) + 1)
            .Construir();

}
