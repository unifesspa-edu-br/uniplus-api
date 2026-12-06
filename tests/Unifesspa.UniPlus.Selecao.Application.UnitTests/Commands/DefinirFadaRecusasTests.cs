namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DefinirFadaRecusasTests
{
    [Fact]
    public async Task Handle_DoisDadosComCondicoesVivas_PreservaTodasAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoComCondicoes();
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        Result resultado = await DefinirFadaCommandHandler.Handle(new(processo.Id, false, null, null, null, null, null),
            repositorio, Substitute.For<IRegraCatalogoReader>(), Substitute.For<IBaseLegalDoFadaReader>(), unidade, CancellationToken.None);
        resultado.Errors.Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("fada", "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva", "MUNICIPIO_A"),
            ("fada", "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva", "MUNICIPIO_B"));
        await unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static ProcessoSeletivo ProcessoComCondicoes()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS FADA", out Guid fase);
        BaseLegalCongelada baseLegal = new(Guid.NewGuid(), "BASE", "PORTARIA", "Portaria", "Base", [("1505536", "Parauapebas", "PA")]);
        ConfiguracaoDoFada fada = ConfiguracaoDoFada.Criar(RegrasDoCatalogoDeTeste.FadaMultiplicativo.Referencia(), 1.20m, null, null, baseLegal).Value!;
        processo.DefinirFada(true, fada).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Dado("MUNICIPIO_A", 0), Dado("MUNICIPIO_B", 1)]).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos([Regra(fase, "MUNICIPIO_A", 0), Regra(fase, "MUNICIPIO_B", 1)]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DadoColetado Dado(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ComRotulo("Município").DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComOrigem(OrigemValoresColeta.MunicipiosDoFada).Construir();

    private static RegraDeComprovacao Regra(Guid fase, string dado, int ordem)
    {
        DocumentoExigido documento = DocumentoExigidoDeTeste.Novo().NaFase(fase)
            .ComTipoDeOrigem(CadastrosVivos.IdentidadeDe($"TIPO_{ordem}"))
            .ComTipo($"TIPO_{ordem}", "Documento", "PESSOAL")
            .Condicional([CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement("1505536")).Value!])
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Portaria", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!])
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao).Criar().Value!;
        return RegraDeComprovacao.CriarRegraDeDocumento(documento, ordem).Value!;
    }
}
