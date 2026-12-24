namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Retirar a banca do edital retira também as que a unidade cadastrou ao lado dela, que passam pelas mesmas conferências.</summary>
public sealed class BancasCadastradasRetiradasComAOrigemTests
{
    private const string Ponteiro = "/cronograma/fases/0/bancasRequeridas";

    private readonly IdentidadeDaBanca _origem = IdentidadesDasBancasDeTeste.Declarada("avaliacao");
    private readonly IdentidadeDaBanca _cadastrada;

    public BancasCadastradasRetiradasComAOrigemTests() => _cadastrada = IdentidadeDaBanca.CadastrarAoLadoDe(_origem);

    [Fact(DisplayName = "Só as cadastradas ao lado da retirada, e ainda não retiradas, saem com ela, no mesmo ponto do documento")]
    public void DasCadastradasAoLado_SoAsDaOrigemRetirada()
    {
        IdentidadeDaBanca outraOrigem = IdentidadesDasBancasDeTeste.Declarada("outra");
        IdentidadeDaBanca deOutraOrigem = IdentidadeDaBanca.CadastrarAoLadoDe(outraOrigem);
        IdentidadeDaBanca jaRetirada = IdentidadeDaBanca.CadastrarAoLadoDe(_origem);
        new PlanoDaRetificacao(new([], []), null) { NumeroDaVersaoNova = 2, BancasRetiradas = [Retirada() with { Id = jaRetirada.Id }] }.RetirarBancas([jaRetirada]);

        IReadOnlyList<BancaRetirada> saem = BancaRetirada.DasCadastradasAoLado([Retirada()], [_origem, _cadastrada, outraOrigem, deOutraOrigem, jaRetirada]);

        saem.Select(static banca => (banca.Id, banca.Ponteiro, banca.CadastradaPelaUnidade)).Should().Equal((_cadastrada.Id, Ponteiro, true));
    }

    [Fact(DisplayName = "A designação e o ato da cadastrada recusam a retirada da origem, e a mensagem diz de qual banca se trata")]
    public void Conferir_CadastradaComDesignacaoEAto_Recusa()
    {
        IReadOnlyList<FieldError> recusas = Conferir([_cadastrada], [_cadastrada.Id], [_cadastrada.Id]);

        recusas.Select(static recusa => (recusa.Error.Code, recusa.Field)).Should().Equal(
            (RetificacaoErrorCodes.BancaComDesignacaoNaoSai, Ponteiro), (RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai, Ponteiro));
        recusas.Should().OnlyContain(static recusa => recusa.Error.Message.StartsWith(
            "A banca que a unidade cadastrou ao lado da banca de nome-chave 'avaliacao' não pode ser retirada, pois ", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Duas cadastradas com o mesmo impedimento recusam uma vez, ao lado da recusa da origem")]
    public void Conferir_DuasCadastradasEAOrigem_NaoRepeteAMesmaRecusa()
    {
        IdentidadeDaBanca segunda = IdentidadeDaBanca.CadastrarAoLadoDe(_origem);

        IReadOnlyList<FieldError> recusas = Conferir([_cadastrada, segunda], [_origem.Id, _cadastrada.Id, segunda.Id], []);

        recusas.Select(static recusa => recusa.Error.Message).Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    private IReadOnlyList<FieldError> Conferir(IdentidadeDaBanca[] cadastradas, HashSet<Guid> comDesignacao, HashSet<Guid> comPublicacao) =>
        ConferenciaDosVinculosDasBancasRetiradas.Conferir(
            [Retirada(), .. BancaRetirada.DasCadastradasAoLado([Retirada()], [_origem, .. cadastradas])],
            new DadosDaExecucao
            {
                Instante = FaseDaRetificacaoDeTeste.Instante,
                FasesIniciadas = FasesIniciadas.Nenhuma,
                ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>(),
                BancasComDesignacaoRegistrada = comDesignacao,
                BancasComDesignacaoEmMontagem = new HashSet<Guid>(),
                AtosDasBancas = AtosDasBancas.Nenhum with { ComPublicacao = comPublicacao },
            });

    private BancaRetirada Retirada() => new(LugarDaBanca.Fase, "prova", _origem.Chave, _origem.Id, Ponteiro);
}
