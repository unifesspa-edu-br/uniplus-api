namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class OrigemDosFormulariosDaRetificacaoTests
{
    [Theory]
    [InlineData(false, 0, 1)]
    [InlineData(true, 1, 0)]
    public void Das_FormularioIntermediarioRetirado_ApontaAoDocumento(bool ordemInvertida, int posicaoA, int posicaoC)
    {
        ProcessoSeletivo processo = ProcessoPublicadoComTresFormularios();
        FormularioProcesso[] ordenados = FormulariosSemRecurso(processo);
        FormularioProcesso recurso = processo.Declaracao().Coleta.Formularios.Single(f => f.Codigo.Valor == "RECURSO_RESULTADO");
        ordenados.Should().HaveCount(3);
        DeclaracoesDoDocumento documento = DocumentoComFormularios(ordemInvertida, ordenados, recurso);
        FormulariosDaRetificacao mudanca = FormulariosDaRetificacao.De(documento, processo.Declaracao());
        mudanca.Retirados.Should().BeEquivalentTo([ordenados[1].Codigo.Valor]);
        Result resultado = processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], [])) with { Formularios = mudanca });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        OrdemDaConfiguracao.Formularios(processo.Declaracao().Coleta.Formularios).Should().Equal(ordenados[0], ordenados[2], recurso);
        OrigemNoDocumento origem = OrigemDosFormulariosDaRetificacao.Das(documento, processo.Declaracao());
        origem.PosicaoDeOrigem("formularios", 0).Should().Be(posicaoA);
        origem.PosicaoDeOrigem("formularios", 1).Should().Be(posicaoC);
    }

    [Fact]
    public void Das_TermoOmitidoDoFormularioMantido_ApontaALista()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        FormularioProcesso formulario = FormularioDeTeste.DaInscricao(processo);
        processo.DefinirTermosDoFormulario(formulario.Codigo, [Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso.Termo("VERACIDADE")], FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        FormularioProcesso recurso = processo.Declaracao().Coleta.Formularios.Single(f => f.Codigo.Valor == "RECURSO_RESULTADO");
        OrigemNoDocumento origem = OrigemDosFormulariosDaRetificacao.Das(Documento([new(4, formulario.Codigo.Valor, null), new(5, recurso.Codigo.Valor, null)]), processo.Declaracao());
        PonteiroNoDocumento.Converter("formularios[0].termos[0].codigo", origem).Should().Be("/formularios/4/termos");
    }

    private static ProcessoSeletivo ProcessoPublicadoComTresFormularios()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        foreach (string codigo in new[] { "NOVO", "OUTRO" })
        {
            FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, false);
            processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }

        Result<VersaoConfiguracao> publicacao = PublicarComDadosPadrao(processo, Relogio());
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        return processo;
    }

    [Fact]
    public void Das_FormularioFinalAusente_UsaIdentidade()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        OrigemNoDocumento origem = OrigemDosFormulariosDaRetificacao.Das(Documento([]), processo.Declaracao());
        origem.Should().BeSameAs(OrigemNoDocumento.Identidade);
    }

    private static DeclaracoesDoDocumento Documento(IReadOnlyList<FormularioNoDocumento> formularios) =>
        new(new(null, null, null, null, null, null, null), []) { Formularios = formularios };

    private static FormularioProcesso[] FormulariosSemRecurso(ProcessoSeletivo processo) =>
        OrdemDaConfiguracao.Formularios(processo.Declaracao().Coleta.Formularios)
            .Where(f => f.Codigo.Valor != "RECURSO_RESULTADO").ToArray();

    private static DeclaracoesDoDocumento DocumentoComFormularios(bool ordemInvertida, FormularioProcesso[] ordenados, FormularioProcesso recurso) =>
        ordemInvertida
            ? Documento([new(0, ordenados[2].Codigo.Valor, null), new(1, ordenados[0].Codigo.Valor, null), new(2, recurso.Codigo.Valor, null)])
            : Documento([new(0, ordenados[0].Codigo.Valor, null), new(1, ordenados[2].Codigo.Valor, null), new(2, recurso.Codigo.Valor, null)]);
}
