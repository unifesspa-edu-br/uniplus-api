namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PreVisualizacaoDoDocumentoDoRecursoTests
{
    private const string Recurso = "RECURSO_RESULTADO";

    [Fact(DisplayName = "A pré-visualização do processo continua listando o documento do formulário de recurso")]
    public async Task Handle_DocumentoDoFormularioDeRecurso_Listado()
    {
        ProcessoSeletivo processo = ProcessoComDocumentoNoRecurso();
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);

        Result<PreVisualizacaoDoProcessoDto> resultado = await PreVisualizarProcessoSeletivoQueryHandler.Handle(
            new(processo.Id, new(null, null, null, null)), repositorio, Catalogo(), Substitute.For<IModalidadeReader>(), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Documentos.Should().ContainSingle().Which.FormularioCodigo.Should().Be(Recurso);
    }

    private static ProcessoSeletivo ProcessoComDocumentoNoRecurso()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — Recurso", out Guid faseId);
        FormularioDoRecursoDeTeste.Definir(processo, faseId);
        RecursoNaEtapaDeTeste.Declarar(processo.Etapas.Single(), Recurso);
        DocumentoExigido documento = DocumentoExigidoDeTeste.Novo()
            .NaFase(faseId)
            .NoFormulario(CodigoDoFormulario.Criar(Recurso).Value!)
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Edital, Anexo III", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!])
            .Criar().Value!;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static IDadoCandidatoReader Catalogo()
    {
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([.. CadastrosVivos.DadosDeModalidade()]));
        return leitor;
    }
}
