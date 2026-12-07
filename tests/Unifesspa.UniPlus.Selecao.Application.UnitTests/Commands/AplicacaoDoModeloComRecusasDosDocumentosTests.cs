namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloComRecusasDosDocumentosTests
{
    [Fact]
    public async Task Aplicar_OrdemRepetidaEDocumentoDesconhecido_DevolveAmbasAsRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao,
            [Item("CERTIFICADO", 0), Item("QUILOMBOLA", 0)], documentos: Documentos());
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, "GrafoFormulario.OrdemDuplicada"),
            ("modelo.conjuntoDeDocumentos.documentosExigidos[0].tipoDocumentoCodigo", "AplicacaoDeModelo.TipoDeDocumentoInexistente"));
    }

    [Fact]
    public async Task Aplicar_SomenteDocumentoDesconhecido_DescartaAlteracoes()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [], documentos: Documentos()));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.conjuntoDeDocumentos.documentosExigidos[0].tipoDocumentoCodigo", "AplicacaoDeModelo.TipoDeDocumentoInexistente"));
        cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Aplicar_ProcessoPublicadoEDocumentoDesconhecido_DevolveAmbasAsRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ProcessoSeletivo processo = ApoioDaCascataDeRemanejamento.NovoProcessoPublicado();
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, [], documentos: Documentos());
        ITipoDocumentoReader tipos = Substitute.For<ITipoDocumentoReader>();
        CadastrosDaAplicacaoDoModelo cadastros = new(cenario.Dados, cenario.Termos, cenario.Modalidades,
            new CadastrosDosDocumentosExigidos(tipos, cenario.Dados, cenario.Modalidades));
        FormularioProcesso formulario = processo.Formularios.Single(f => f.Codigo.Valor == "INSCRICAO");
        Result<AplicacaoDeModeloDto> resultado = await new AplicacaoDoModeloDeFormulario(processo, formulario, modelo, cadastros, cenario.UnitOfWork).AplicarAsync(CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, "ProcessoSeletivo.MutacaoPosPublicacaoBloqueada"),
            ("modelo.conjuntoDeDocumentos.documentosExigidos[0].faseCodigo", "AplicacaoDeModelo.FaseDoDocumentoInexistente"),
            ("modelo.conjuntoDeDocumentos.documentosExigidos[0].tipoDocumentoCodigo", "AplicacaoDeModelo.TipoDeDocumentoInexistente"));
    }

    private static ConjuntoDeDocumentosDoModeloInput Documentos() =>
        ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(DocumentoDoModelo("INEXISTENTE", "PCD"));
}
