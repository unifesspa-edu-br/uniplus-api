namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class InterrupcoesDaAnaliseDaRetificacaoTests
{
    [Fact]
    public async Task Analisar_FusoAusente_InterrompeComoOEnvio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.Servicos.ComFusoDaConferencia(new ResolvedorFusoIndisponivelDeTeste());
        await ConferirInterrupcaoAsync(cenario, "ProcessoSeletivo.FusoInstitucionalNaoReconhecido");
    }

    [Fact]
    public async Task Analisar_GeoDoCatalogoIndisponivel_InterrompeComoOEnvio()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        processo.DefinirProvaPresencial(true, [new("1504208", "PA")], 100).IsSuccess.Should().BeTrue();
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("CIDADE_DE_PROVA", 0).DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComOrigem(OrigemValoresColeta.MunicipiosDaProvaPresencial).Construir()]).IsSuccess.Should().BeTrue();
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial.MunicipiosConferidosNoGeo municipios = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial.MunicipiosConferidosNoGeo.De(
            new Dictionary<string, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial.ResultadoDoMunicipioNoGeo>
            { ["1504208"] = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial.ResultadoDoMunicipioNoGeo.Conferido("Marabá") });
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo,
            PublicacaoDeTeste.Publicar(processo, cadastros: CadastrosDeTeste.Para(processo).ComMunicipios(municipios)));
        cenario.Servicos.Geo.ConferirMunicipioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel, "Geo indisponível")));
        await ConferirInterrupcaoAsync(cenario, ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
    }

    private static async Task ConferirInterrupcaoAsync(CenarioDeRetificacaoPublicada cenario, string codigo)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id, "{}", []);
        (Result envio, _) = await servicos.RetificarAsync(comando);
        Result<AnaliseDaRetificacaoDto> analise = await Criar(servicos).AnalisarAsync(Consulta(comando), CancellationToken.None);
        envio.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
        analise.IsFailure.Should().BeTrue();
        analise.Errors.Should().Equal(envio.Errors);
    }

    private static RetificarProcessoSeletivoCommand Comando(Guid id, string documento, IReadOnlyList<CicloNovoNoPedido?> ciclos) =>
        new(id, PrecondicaoIfMatch.Curinga, documento, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto(), ciclos);

    private static AnalisarRetificacaoQuery Consulta(RetificarProcessoSeletivoCommand comando) =>
        new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!),
            comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);

    private static AnaliseDaRetificacao Criar(ServicosDoCongelamentoDeTeste servicos, IEsquemaDoDocumentoDaConfiguracao? esquema = null)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(), servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia(), servicos.AssinantesDasFasesNaAnalise());
        return new(servicos.Repositorio, verificador, servicos.UnitOfWork, servicos.LeituraDoPedido(esquema ?? ServicosDoCongelamentoDeTeste.EsquemaVazio()), servicos.LeituraDaBase(), conferencia);
    }
}
