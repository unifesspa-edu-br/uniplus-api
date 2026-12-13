namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Ao congelar, as modalidades da banca e as dos itens saem numa só consulta ao cadastro vivo; a que o cadastro perdeu é recusada e a renomeada traz a origem atual.</summary>
public sealed class ReconferenciaDasModalidadesDasBancasTests
{
    private static ModalidadeView Viva(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, null, "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, null, null, null, null, PredicadoDnf.SemClausula, null, null);

    private static ModalidadeDaConvocacaoCopiada Copia(string codigo) => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7());

    private static ProcessoSeletivo ProcessoComBanca(string[] daBanca, string?[] daItem)
    {
        BancaRequerida banca = BancaRequerida.Criar(
            ChaveLocal.Criar("analise").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
            [],
            BancasDeTeste.Regra());
        banca.DeclararModalidades([.. daBanca.Select(Copia)]);
        banca.DeclararItensDeConferencia([ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Verificar.", 1, [.. daItem.Select(static codigo => Copia(codigo!))])]);

        return ProcessoSeletivoConformeBuilder.Criar("PS Reconferência", [banca], out _);
    }

    private static IModalidadeReader Cadastro(params ModalidadeView[] vivas)
    {
        IModalidadeReader leitor = Substitute.For<IModalidadeReader>();
        leitor.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(vivas);

        return leitor;
    }

    [Fact(DisplayName = "As modalidades da banca e as do item usam uma só consulta e voltam com a origem atual do cadastro")]
    public async Task BancaEItem_UmaConsultaComAOrigemAtual()
    {
        ModalidadeView ac = Viva("AC");
        ModalidadeView acPcd = Viva("AC_PCD");
        IModalidadeReader leitor = Cadastro(ac, acPcd);

        Result<IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada>> resultado =
            await ReconferenciaDasModalidadesDasBancas.ConferirAsync(ProcessoComBanca(["AC", "AC_PCD"], ["AC_PCD"]), leitor, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Select(static par => (par.Key, par.Value.OrigemId)).Should().BeEquivalentTo([("AC", ac.Id), ("AC_PCD", acPcd.Id)]);
        await leitor.Received(1).ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A modalidade do item que o cadastro desativou é recusada no campo do item, depois das recusas da banca")]
    public async Task ModalidadeDesativada_RecusaNoItemDepoisDaBanca()
    {
        Result<IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada>> resultado =
            await ReconferenciaDasModalidadesDasBancas.ConferirAsync(ProcessoComBanca(["AC", "XX"], ["AC", "YY"]), Cadastro(Viva("AC")), CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fases[0].bancasRequeridas[0].modalidadesDaConvocacao[1]", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida),
            ("fases[0].bancasRequeridas[0].itensDeConferencia[0].modalidadesDaConvocacao[1]", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida));
    }

    [Fact(DisplayName = "Sem modalidade declarada pela banca nem pelos itens, o cadastro não é consultado")]
    public async Task SemModalidades_NaoConsulta()
    {
        BancaRequerida banca = BancaRequerida.Criar(
            ChaveLocal.Criar("analise").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
            [],
            BancasDeTeste.Regra());
        banca.DeclararItensDeConferencia([ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Verificar.", 1)]);
        IModalidadeReader leitor = Cadastro();

        Result<IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada>> resultado =
            await ReconferenciaDasModalidadesDasBancas.ConferirAsync(ProcessoSeletivoConformeBuilder.Criar("PS Sem modalidades", [banca], out _), leitor, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        await leitor.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
    }
}
