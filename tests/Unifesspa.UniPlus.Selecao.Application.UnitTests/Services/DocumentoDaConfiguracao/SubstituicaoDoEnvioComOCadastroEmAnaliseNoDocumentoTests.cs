namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class SubstituicaoDoEnvioComOCadastroEmAnaliseNoDocumentoTests
{
    [Theory]
    [InlineData(false, "", null)]
    [InlineData(true, "", null)]
    [InlineData(false, ", \"permiteEnviarComOCadastroEmAnalise\": false", false)]
    [InlineData(false, ", \"permiteEnviarComOCadastroEmAnalise\": true", true)]
    [InlineData(true, ", \"permiteEnviarComOCadastroEmAnalise\": true", true)]
    [InlineData(true, ", \"permiteEnviarComOCadastroEmAnalise\": false", false)]
    public void SubstituirFormulario_DocumentoIntegral_ConservaIdentidadeEAdotaDeclaracao(bool valorGravado, string declaracao, bool? valorEsperado)
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        Definir(processo, valorGravado ? ", \"permiteEnviarComOCadastroEmAnalise\": true" : ", \"permiteEnviarComOCadastroEmAnalise\": false");
        FormularioProcesso gravado = processo.Formularios.Single();
        Guid identidade = gravado.Id;
        gravado.PermiteEnviarComOCadastroEmAnalise.Should().Be(valorGravado);

        Definir(processo, declaracao);

        FormularioProcesso resultante = processo.Formularios.Single();
        resultante.Id.Should().Be(identidade);
        resultante.PermiteEnviarComOCadastroEmAnalise.Should().Be(valorEsperado);
    }

    private static void Definir(ProcessoSeletivo processo, string declaracao)
    {
        FormularioProcesso formulario = LerFormulario(declaracao);
        FormularioDeclarado declarado = new(formulario.Codigo, formulario.FaseId, formulario.Obrigatorio);
        RegrasDeEnvioDoFormulario envio = new(formulario.ConsequenciaDaFaltaDeEnvio, formulario.PrazoDeEnvio, formulario.EtapaProdutoraChave, formulario.PermiteEnviarComOCadastroEmAnalise);
        Result resultado = processo.DefinirFormulario(declarado, formulario.Titulo, formulario.Paginas, null, envio, CatalogoDosDadosCitados.Vazio, PosicoesEnviadas.Nenhuma);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private static FormularioProcesso LerFormulario(string declaracao)
    {
        string documento = $$"""
            { "formularios": [{ "codigo": "HABILITACAO", "obrigatorio": true, "titulo": "Formulario",
              "paginas": [{ "codigo": "DADOS", "tipo": "SECAO", "titulo": "Dados" },
                { "codigo": "REVISAO", "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisao" }] {{declaracao}} }] }
            """;
        DeclaracoesDoDocumento lidas = DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(documento)!.AsObject());
        CadastrosCitadosNoDocumento cadastros = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        ColetaLida coleta = ColetaLida.Ler(lidas, cadastros, LeituraDasFases.Ler(lidas.Fases, cadastros));
        coleta.Origem.PartesRecusadas.Should().BeEmpty();
        return coleta.Coleta.Formularios.Should().ContainSingle().Subject;
    }
}
