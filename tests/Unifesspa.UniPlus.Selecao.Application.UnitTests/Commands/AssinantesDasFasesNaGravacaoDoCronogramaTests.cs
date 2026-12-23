namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>
/// Quem assina o documento de cada fase: a gravação do cronograma aceita a lista, guarda a ordem enviada, a mantém quando
/// o cliente a devolve e a retira quando ele a omite. Só a pessoa que o cadastro não reconhece,
/// por falta do primeiro aceite ou de cadastro, recusa a gravação.
/// </summary>
public sealed class AssinantesDasFasesNaGravacaoDoCronogramaTests
{
    private const string ContaA = "conta-ficticia-a";
    private const string ContaB = "conta-ficticia-b";

    [Fact(DisplayName = "A fase nova guarda os assinantes na ordem enviada")]
    public async Task Definir_FaseNovaComAssinantes_GuardaNaOrdemEnviada()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        await cenario.DefinirFasesAceitasAsync(fase with { Assinantes = [ContaB, ContaA] });

        CodigosGravados(cenario).Should().Equal(ContaB, ContaA);
    }

    [Fact(DisplayName = "Regravar o cronograma devolvendo a mesma lista mantém os assinantes da fase")]
    public async Task Definir_RegravandoComAMesmaLista_MantemOsAssinantes()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Assinantes = [ContaA, ContaB] };
        await cenario.DefinirFasesAceitasAsync(fase);

        await cenario.DefinirFasesAceitasAsync(fase with { Fim = fase.Fim!.Value.AddDays(5) });

        CodigosGravados(cenario).Should().Equal(ContaA, ContaB);
    }

    [Fact(DisplayName = "Regravar o cronograma sem a lista retira os assinantes da fase")]
    public async Task Definir_RegravandoSemALista_RetiraOsAssinantes()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Assinantes = [ContaA, ContaB] };
        await cenario.DefinirFasesAceitasAsync(fase);

        await cenario.DefinirFasesAceitasAsync(fase with { Assinantes = null });

        CodigosGravados(cenario).Should().BeEmpty();
    }

    [Fact(DisplayName = "Regravar o cronograma com a lista vazia retira os assinantes da fase")]
    public async Task Definir_RegravandoComListaVazia_RetiraOsAssinantes()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Assinantes = [ContaA] };
        await cenario.DefinirFasesAceitasAsync(fase);

        await cenario.DefinirFasesAceitasAsync(fase with { Assinantes = [] });

        CodigosGravados(cenario).Should().BeEmpty();
    }

    [Fact(DisplayName = "A pessoa inativa e sem aceite vigente não recusa a gravação")]
    public async Task Definir_PessoaInativa_NaoRecusaAGravacao()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao()).ComAssinanteInativoNoCadastro(ContaA);
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        await cenario.DefinirFasesAceitasAsync(fase with { Assinantes = [ContaA] });

        CodigosGravados(cenario).Should().Equal(ContaA);
    }

    [Fact(DisplayName = "O código com caractere nulo é recusado como pessoa fora do cadastro, e nunca chega à consulta do cadastro")]
    public async Task Definir_CodigoComCaractereNulo_RecusaSemConsultar()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        Result resultado = await cenario.DefinirFasesAsync(fase with { Assinantes = ["conta\0ficticia"] });

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        (recusa.Field, recusa.Error.Code).Should().Be(("fases[0].assinantes[0]", AssinantesErrorCodes.NaoCadastrado));
        await cenario.Assinantes.DidNotReceive().ListarPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Any(codigo => codigo.Contains('\0', StringComparison.Ordinal))), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O campo da recusa usa a posição da fase no corpo enviado, e não a ordem dela no cronograma")]
    public async Task Definir_FasesForaDeOrdem_RecusaNaPosicaoDoCorpo()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput segundaNaOrdem = cenario.CadastrarFase(TipoFaseRecorrivel()) with { Ordem = 2, Produtos = [] };
        FaseCronogramaInput primeiraNaOrdem = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Produtos = [], Assinantes = ["conta-desconhecida"] };

        Result resultado = await cenario.DefinirFasesAsync(segundaNaOrdem, primeiraNaOrdem);

        resultado.Errors.Select(static recusa => recusa.Field).Should().Equal("fases[1].assinantes[0]");
    }

    [Fact(DisplayName = "A fase sem assinantes não consulta o cadastro de assinantes")]
    public async Task Definir_SemAssinantes_NaoConsultaOCadastro()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        await cenario.DefinirFasesAceitasAsync(fase);

        await cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "A pessoa que não consta do cadastro é recusada na posição dela, sem citar o código enviado")]
    public async Task Definir_PessoaForaDoCadastro_RecusaNaPosicao()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        Result resultado = await cenario.DefinirFasesAsync(fase with { Assinantes = [ContaA, "conta-desconhecida"] });

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("fases[0].assinantes[1]");
        recusa.Error.Code.Should().Be(AssinantesErrorCodes.NaoCadastrado);
        recusa.Error.Message.Should().Contain("posição 2").And.NotContain("conta-desconhecida");
        cenario.Processo.CronogramaFases.Should().BeEmpty("a recusa não grava o cronograma");
    }

    [Fact(DisplayName = "Pessoa repetida não recusa a gravação: a conferência da publicação a aponta")]
    public async Task Definir_PessoaRepetida_NaoRecusaAGravacao()
    {
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal());

        await cenario.DefinirFasesAceitasAsync(fase with { Assinantes = [ContaA, ContaA] });

        CodigosGravados(cenario).Should().Equal(ContaA, ContaA);
    }

    [Fact(DisplayName = "A pessoa fora do cadastro e a unidade inexistente de outra fase são recusadas juntas, na ordem da lista")]
    public async Task Definir_AssinanteDesconhecidoComOutraRecusa_RecusaJuntas()
    {
        Guid unidadeExcluida = Guid.Parse("a1d0ec10-0000-7000-8000-00000000ffff");
        CenarioDoCronogramaDeFases cenario = CenarioComAsDuasContas().SemAUnidadeNoCadastro(unidadeExcluida);
        FaseCronogramaInput primeira = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { Produtos = [], Assinantes = [ContaA, "conta-desconhecida"] };
        FaseCronogramaInput segunda = cenario.CadastrarFase(TipoFaseRecorrivel()) with { Ordem = 2, Produtos = [], UnidadeResponsavelId = unidadeExcluida };

        Result resultado = await cenario.DefinirFasesAsync(primeira, segunda);

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("fases[1].unidadeResponsavelId", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("fases[0].assinantes[1]", AssinantesErrorCodes.NaoCadastrado));
    }

    private static CenarioDoCronogramaDeFases CenarioComAsDuasContas() =>
        CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao()).ComAssinantesNoCadastro(ContaA, ContaB);

    private static IReadOnlyList<string> CodigosGravados(CenarioDoCronogramaDeFases cenario) =>
        cenario.Processo.CronogramaFases.Single().Assinantes?.Codigos ?? [];
}
