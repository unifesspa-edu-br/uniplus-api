namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>
/// O que a fase publica: o <see cref="DefinirCronogramaFasesCommandHandler"/> confere cada produto contra o
/// catálogo de tipos de ato (o papel só cabe em ato que o catálogo classifica como resultado) e acumula as
/// recusas, cada uma no campo do produto que a causou (ADR-0125).
/// </summary>
public sealed class DefinirCronogramaFasesProdutosDaFaseTests
{
    [Fact]
    public async Task Handle_BancaDoProdutoEPosteriorOmissao_GravaERetiraDeclaracao()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with
        {
            Produtos = [ProdutoDaClassificacao("DEFINITIVO") with { BancaResponsavelChave = "banca" }],
        };
        (await cenario.DefinirFasesAsync(fase)).IsSuccess.Should().BeTrue();
        cenario.Processo.CronogramaFases.Single().Produtos.Single().BancaResponsavelChave.Should().Be("banca");

        FaseCronogramaInput semBanca = fase with { Produtos = [ProdutoDaClassificacao("DEFINITIVO")] };
        (await cenario.DefinirFasesAsync(semBanca)).IsSuccess.Should().BeTrue();
        cenario.Processo.CronogramaFases.Single().Produtos.Single().BancaResponsavelChave.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ListaDeBancasQuePublicam_GravaNaOrdemDeclarada()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        await cenario.DefinirFasesAceitasAsync(fase.PublicadaPelasBancas(["banca_a", "banca_b"]));

        cenario.ChavesDasBancasQuePublicam().Should().Equal("banca_a", "banca_b");
    }

    public static TheoryData<string[]?, string[]> ReedicoesDasBancas => new()
    {
        { ["banca_b", "banca_a"], ["banca_b", "banca_a"] },
        { [], [] },
        { null, [] },
    };

    [Theory]
    [MemberData(nameof(ReedicoesDasBancas))]
    public async Task Handle_ReedicaoDasBancasQuePublicam_SubstituiALista(string[]? declaradas, string[] esperadas)
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());
        await cenario.DefinirFasesAceitasAsync(fase.PublicadaPelasBancas(["banca_a", "banca_b"]));

        await cenario.DefinirFasesAceitasAsync(fase.PublicadaPelasBancas(declaradas));

        cenario.ChavesDasBancasQuePublicam().Should().Equal(esperadas);
    }

    [Fact]
    public async Task Handle_ListaComChaveInvalidaERepetida_RecusaCadaChaveJuntaComAsDemaisCausasDoProduto()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with
        {
            Produtos = [ProdutoDaClassificacao(null) with { BancasQuePublicamChaves = ["banca_a", "Invalida", "banca_a"] }],
        };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].produtos[0].papel", "ProcessoSeletivo.ResultadoDeclaradoSemPapel"),
            ("fases[0].produtos[0].bancasQuePublicamChaves[1]", "DocumentoDaConfiguracao.ValorInvalido"),
            ("fases[0].produtos[0].bancasQuePublicamChaves[2]", "DocumentoDaConfiguracao.ChaveRepetida"));
    }

    [Fact(DisplayName = "CA-02: produto cujo tipo de ato não tem versão vigente no catálogo é recusado com ProdutoDaFase.AtoNaoEncontradoNoCatalogo")]
    public async Task Handle_ProdutoSemVersaoVigenteNoCatalogo_Recusa()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().SemVersaoVigenteDoTipoDeAto(AtoDaClassificacao);
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().ContainSingle()
            .Which.Should().Match<FieldError>(e =>
                e.Field == "fases[0].produtos[0].atoCodigo"
                && e.Error.Code == "ProdutoDaFase.AtoNaoEncontradoNoCatalogo");
    }

    [Fact(DisplayName = "Tipo classificado como resultado declarado sem papel pela fase é recusado com ProcessoSeletivo.ResultadoDeclaradoSemPapel")]
    public async Task Handle_ResultadoSemPapel_Recusa()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Produtos = [ProdutoDaClassificacao(null)] };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e =>
            e.Field == "fases[0].produtos[0].papel"
            && e.Error.Code == "ProcessoSeletivo.ResultadoDeclaradoSemPapel");
    }

    // A 2ª fase declara papel num ato que o catálogo não classifica como resultado: o field precisa levar o
    // índice da fase E o do produto dentro dela.
    [Fact(DisplayName = "ADR-0125: recusa de produto na SEGUNDA fase do payload carrega o índice da fase e o do item no field")]
    public async Task Handle_SegundaFaseComPapelEmAtoQueNaoEhResultado_PrefixaIndiceNoField()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho()
            .ComTipoDeAto(TipoAtoDaClassificacao()).ComTipoDeAto(TipoAtoDoComunicado());
        FaseCronogramaInput primeira = cenario.CadastrarFase(TipoFaseRecorrivel());
        FaseCronogramaInput cadastrada = cenario.CadastrarFase(TipoFaseDoResultadoFinal());
        FaseCronogramaInput segunda = cadastrada with { Ordem = 2, Produtos = [ProdutoDoComunicado("DEFINITIVO")] };

        Result resultado = await cenario.DefinirFasesAsync(primeira, segunda);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => e.Field).Should().BeEquivalentTo(["fases[1].produtos[0].papel"]);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProdutoDaFase.PapelEmAtoQueNaoEhResultado");
    }

    // A fase padrão de resultado com o período NO_EDITAL sem início nem fim dispara JanelaObrigatoriaEmDataNoEdital
    // (sem campo próprio, porque afeta os dois lados do período); ele precisa ficar rastreável à fase de índice 0,
    // mesmo sem campo específico.
    [Fact(DisplayName = "ADR-0125: erro sem campo próprio (JanelaObrigatoriaEmDataNoEdital) é prefixado só com fases[i], nunca fica sem campo")]
    public async Task Handle_ErroSemCampoProprio_PrefixaComIndiceDaFaseSemDeixarCampoNulo()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho();
        FaseCronogramaInput cadastrada = cenario.CadastrarFase(TipoFaseDoResultadoFinal());
        FaseCronogramaInput fase = cadastrada with { Inicio = null, Fim = null, Produtos = [] };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            ("fases[0]", "FaseCronograma.JanelaObrigatoriaEmDataNoEdital", "A fase com data fixada no edital exige início e término do período."));
        resultado.Errors.Should().NotContain(e => e.Field == null);
    }

    [Fact(DisplayName = "CA-02 (contraprova): produto SEM papel num ato que não é resultado é aceito")]
    public async Task Handle_ProdutoSemPapelEmAtoQueNaoEhResultado_Aceita()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDoComunicado());
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Produtos = [ProdutoDoComunicado(null)] };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.CronogramaFases.Should().ContainSingle()
            .Which.ProduzResultado.Should().BeFalse("publicar aviso não torna a fase produtora de resultado");
    }

    [Fact(DisplayName = "CA-02: papel fora do vocabulário é recusado com ProdutoDaFase.PapelDesconhecido, sem virar produto sem papel")]
    public async Task Handle_PapelForaDoVocabulario_Recusa()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Produtos = [ProdutoDaClassificacao("PRELIMINARY")] };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue(
            "aceitar o token desconhecido como ausência de papel transformaria erro de digitação em fase que deixa de produzir resultado, em silêncio");
        resultado.Errors.Should().ContainSingle()
            .Which.Should().Match<FieldError>(e =>
                e.Field == "fases[0].produtos[0].papel"
                && e.Error.Code == "ProdutoDaFase.PapelDesconhecido");
    }

    [Fact(DisplayName = "ADR-0125: dois produtos com problemas distintos acumulam as duas recusas, cada uma com o índice do item")]
    public async Task Handle_DoisProdutosComProblemasDistintos_AcumulaAsDuasRecusas()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho()
            .ComTipoDeAto(TipoAtoDoComunicado()).SemVersaoVigenteDoTipoDeAto("ATO_INEXISTENTE");
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with
        {
            Produtos = [ProdutoDoComunicado("PRELIMINAR"), new ProdutoDaFaseInput("ATO_INEXISTENTE", null)],
        };

        Result resultado = await cenario.DefinirFasesAsync(fase);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => e.Field).Should().BeEquivalentTo(
            ["fases[0].produtos[0].papel", "fases[0].produtos[1].atoCodigo"],
            "uma coleção mal declarada erra em vários itens ao mesmo tempo, e devolver só o primeiro faria o operador descobrir os demais numa sequência de tentativas");
    }

    [Fact(DisplayName = "O catálogo é lido UMA vez por código, mesmo quando duas fases publicam o mesmo ato")]
    public async Task Handle_MesmoAtoEmDuasFases_ResolveOCatalogoUmaVez()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        FaseCronogramaInput primeira = cenario.CadastrarFase(TipoFaseDoResultadoFinal());
        FaseCronogramaInput segunda = cenario.CadastrarFase(TipoFaseRecorrivel()) with { Ordem = 2 };

        Result resultado = await cenario.DefinirFasesAsync(primeira, segunda);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await cenario.TipoAtoPublicadoReader.Received(1)
            .ObterVigenteAsync(AtoDaClassificacao, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
    }
}
