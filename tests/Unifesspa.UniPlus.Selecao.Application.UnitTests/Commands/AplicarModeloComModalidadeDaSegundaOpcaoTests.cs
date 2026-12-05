namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicarModeloComModalidadeDaSegundaOpcaoTests
{
    [Fact]
    public async Task Aplicar_SegundaOpcaoDependeDeModalidade_CopiaRegraDaAplicabilidade()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        PrepararOfertas(cenario);
        cenario.Catalogo.Add(cenario.Catalogo.Single(d => d.Codigo == "MODALIDADE") with
        { Codigo = "MODALIDADE_SEGUNDA_OPCAO", Nome = "Modalidade da segunda opção", Binding = "ATRIBUTO_CANDIDATO:MODALIDADE_SEGUNDA_OPCAO" });
        DadoColetadoInput item = ItemQueCita(Item("QUILOMBOLA", 1), "MODALIDADE_SEGUNDA_OPCAO", "ALGUM_DE", new[] { "AC" });
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0), item]));
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(e => e.Error.Message)));
        resultado.Value!.DerivacoesCopiadas.Should().Equal(OrigemEscolar.DadoEgresso);
        cenario.Processo.RegrasDerivacao.Should().ContainSingle().Which.CodigoDado.Should().Be(OrigemEscolar.DadoEgresso);
    }

    private static void PrepararOfertas(CenarioDaAplicacaoDoModeloDeFormulario cenario)
    {
        ModalidadeSelecionada ampla = Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula);
        ModalidadeSelecionada reservada = Ofertada("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, Quando(OrigemEscolar.DadoEgresso, true));
        cenario.Ofertar(ampla);
        cenario.Processo.DefinirDistribuicaoVagas([Oferta(OfertaCursoDeTeste.Medicina, ampla), Oferta(OfertaCursoDeTeste.Pedagogia, reservada)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        cenario.Processo.DefinirOpcoesDeCurso(new OpcoesDeCursoDoProcesso(2, false)).IsSuccess.Should().BeTrue();
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(CopiaDaOfertaDeCurso curso, ModalidadeSelecionada modalidade) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.NewGuid(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 10, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(), Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { OfertaCurso = curso }).Value!;

    [Fact]
    public async Task Aplicar_ProcessoComUmaOpcao_RecusaODadoSemRepetirACitacao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = ModalidadeNaAplicacaoDoModeloDeTeste.Cenario();
        cenario.Processo.DefinirOpcoesDeCurso(new OpcoesDeCursoDoProcesso(1, false)).IsSuccess.Should().BeTrue();
        cenario.Catalogo.Add(cenario.Catalogo.Single(d => d.Codigo == "MODALIDADE") with
        { Codigo = "MODALIDADE_SEGUNDA_OPCAO", Nome = "Modalidade da segunda opção", Binding = "ATRIBUTO_CANDIDATO:MODALIDADE_SEGUNDA_OPCAO" });
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "MODALIDADE_SEGUNDA_OPCAO", "ALGUM_DE", new[] { "AC" });
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item]));
        FieldError recusa = resultado.Errors.Should().ContainSingle().Which;
        recusa.Error.Code.Should().Be(AplicacaoDeModeloErrorCodes.DerivadoSemRegra);
        recusa.Error.Message.Should().Be("O modelo cita o dado 'Modalidade da segunda opção' (dado calculado), que o processo não calcula: o processo oferece uma só opção de curso. Retire a citação ou habilite a segunda opção.");
    }
}
