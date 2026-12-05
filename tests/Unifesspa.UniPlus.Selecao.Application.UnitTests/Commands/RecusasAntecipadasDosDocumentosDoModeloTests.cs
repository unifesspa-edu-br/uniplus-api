namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class RecusasAntecipadasDosDocumentosDoModeloTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();

    [Fact]
    public async Task Aplicar_ListasNaoOfertadasEFaseETipoInexistentes_AcumulaRecusasDosDocumentos()
    {
        PrepararCenario();
        OpcaoDeAtendimentoDoProcesso();
        _cenario.SemTipoDeDocumento("CERTIDAO_NASCIMENTO");
        DocumentoExigidoDoModeloInput modalidade = Documento("LAUDO_MEDICO", "MODALIDADE", "ALGUM_DE", ["AC_PCD", "LB_PCD"]) with { FaseCodigo = "INEXISTENTE" };
        DocumentoExigidoDoModeloInput atendimento = Documento("CERTIDAO_NASCIMENTO", "OPCAO_DO_PROCESSO", "NENHUM_DE", ["NAO_OFERTADA"]);
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(modalidade, atendimento));
        resultado.Errors.Should().HaveCount(4);
        resultado.Errors.Should().Contain(e => e.Error.Code == "AplicacaoDeModelo.FaseDoDocumentoInexistente");
        resultado.Errors.Should().Contain(e => e.Error.Code == "AplicacaoDeModelo.TipoDeDocumentoInexistente");
        resultado.Errors.Should().Contain(e => e.Error.Code == "PredicadoDnf.ValorForaDoDominio" && e.Error.Message.Contains("AC_PCD', 'LB_PCD", StringComparison.Ordinal));
        resultado.Errors.Should().Contain(e => e.Error.Code == "PredicadoDnf.ValorForaDoDominio" && e.Error.Message == "O valor informado não está entre os valores permitidos para o dado.");
    }

    [Fact]
    public async Task Aplicar_ListaOfertadaNoDocumento_CopiaCondicao()
    {
        PrepararCenario();
        DocumentoExigidoDoModeloInput documento = Documento("LAUDO_MEDICO", "CONDICAO_ATENDIMENTO", "ALGUM_DE", ["PCD"]);
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(documento));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
        _cenario.Processo.DocumentosExigidos.Single().Condicoes.Should().Contain(c => c.Dado == "CONDICAO_ATENDIMENTO" && c.Operador == Operador.AlgumDe && c.Valor[0].GetString() == "PCD");
    }

    private void PrepararCenario()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado();
        _cenario.Ofertar(Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula));
    }

    private void OpcaoDeAtendimentoDoProcesso()
    {
        int indice = _cenario.Catalogo.FindIndex(static dado => dado.Codigo == "CONDICAO_ATENDIMENTO");
        _cenario.Catalogo.Add(_cenario.Catalogo[indice] with { Codigo = "OPCAO_DO_PROCESSO", Binding = "CAMPO_FORMULARIO:OPCAO_DO_PROCESSO", ValoresDominio = null, ValoresDominioDeclarados = null, FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso) });
    }

    private static DocumentoExigidoDoModeloInput Documento(string tipo, string dado, string operador, string[] valores) =>
        DocumentoDoModelo(tipo, "PCD") with { Quando = [[new CondicaoPrecondicaoInput(dado, operador, JsonSerializer.SerializeToElement(valores))]] };
}
