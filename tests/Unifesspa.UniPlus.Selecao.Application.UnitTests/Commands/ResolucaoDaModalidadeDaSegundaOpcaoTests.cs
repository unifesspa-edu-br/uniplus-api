namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResolucaoDaModalidadeDaSegundaOpcaoTests
{
    [Theory]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, true)]
    public void DerivadosResolvidos_OpcoesEModalidade_ExigeAmbas(int numero, bool calculaModalidade, bool esperado)
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("Processo", OrigemCandidatos.InscricaoPropria);
        processo.DefinirOpcoesDeCurso(new OpcoesDeCursoDoProcesso(numero, false)).IsSuccess.Should().BeTrue();
        HashSet<string> conhecidos = calculaModalidade ? ["MODALIDADE"] : [];
        VocabularioDeDados.DerivadosDoSistemaResolvidos(processo, conhecidos)
            .Contains("MODALIDADE_SEGUNDA_OPCAO").Should().Be(esperado);
    }
    [Theory]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, true)]
    public void QueOProcessoResolve_OpcoesEModalidade_ExigeAmbas(int numero, bool calculaModalidade, bool esperado)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirOpcoesDeCurso(new OpcoesDeCursoDoProcesso(numero, false)).IsSuccess.Should().BeTrue();
        if (calculaModalidade)
        {
            cenario.Processo.DefinirDistribuicaoVagas([Oferta(OfertaCursoDeTeste.Medicina), Oferta(OfertaCursoDeTeste.Pedagogia)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        }
        cenario.Catalogo.Add(cenario.Catalogo.Single(d => d.Codigo == "MODALIDADE") with
        { Codigo = "MODALIDADE_SEGUNDA_OPCAO", Binding = "ATRIBUTO_CANDIDATO:MODALIDADE_SEGUNDA_OPCAO" });
        VocabularioDeDados.QueOProcessoResolve(cenario.Processo, cenario.Catalogo, OrigemNoDocumento.Identidade)
            .Contains("MODALIDADE_SEGUNDA_OPCAO").Should().Be(esperado);
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(CopiaDaOfertaDeCurso curso) => ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
        new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 10,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(),
            Modalidades = [CenarioDaAplicacaoDoModeloDeFormulario.Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula)]
        },
        new DadosDaOfertaNoCadastro { OfertaCurso = curso }).Value!;

}
