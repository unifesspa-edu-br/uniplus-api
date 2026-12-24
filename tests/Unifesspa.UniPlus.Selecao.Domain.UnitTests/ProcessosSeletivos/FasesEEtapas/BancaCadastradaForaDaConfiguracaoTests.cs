namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>A configuração do processo e a retificação só tratam das bancas que o edital declara.</summary>
public sealed class BancaCadastradaForaDaConfiguracaoTests
{
    private readonly IdentidadeDaBanca _origem = IdentidadesDasBancasDeTeste.Declarada();
    private readonly IdentidadeDaBanca _cadastrada;

    public BancaCadastradaForaDaConfiguracaoTests() => _cadastrada = IdentidadeDaBanca.CadastrarAoLadoDe(_origem);

    [Fact(DisplayName = "A comparação com o que foi declarado não retira nem inclui a banca cadastrada")]
    public void Planejar_ComBancaCadastrada_NaoARetira()
    {
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([_cadastrada], [], [], new([]));

        troca.Saem.Should().BeEmpty();
        troca.Entram.Should().BeEmpty();
    }

    [Fact(DisplayName = "A conferência das bancas traz a declarada e não a cadastrada")]
    public void DasIdentidades_ComBancaCadastrada_SoTrazADeclarada()
    {
        ConferenciasDasBancasPorChave conferencias = ConferenciasDasBancasPorChave.DasIdentidades([_origem, _cadastrada]);

        conferencias.Buscar(_origem.Chave).Should().NotBeNull();
        conferencias.Buscar(_cadastrada.Chave).Should().BeNull();
    }

    [Fact(DisplayName = "Retirar a banca do edital retira, na mesma versão, as cadastradas ao lado dela e nenhuma outra")]
    public void RetirarBancas_Origem_RetiraAsCadastradasDela()
    {
        IdentidadeDaBanca outraOrigem = IdentidadesDasBancasDeTeste.Declarada("outra");
        IdentidadeDaBanca deOutraOrigem = IdentidadeDaBanca.CadastrarAoLadoDe(outraOrigem);
        IdentidadeDaBanca segunda = IdentidadeDaBanca.CadastrarAoLadoDe(_origem);

        RetirarAOrigem([_origem, _cadastrada, segunda, outraOrigem, deOutraOrigem]);

        new[] { _origem, _cadastrada, segunda }.Should().OnlyContain(static banca => banca.RetiradaNaVersao == 3);
        new[] { outraOrigem, deOutraOrigem }.Should().OnlyContain(static banca => !banca.EstaRetirada());
    }

    [Fact(DisplayName = "A chave da banca cadastrada não entra entre as chaves retiradas do edital")]
    public void ChavesRetiradas_ComBancaCadastrada_SoTrazADeclarada()
    {
        RetirarAOrigem([_origem, _cadastrada]);

        IdentidadeDaBanca.ChavesRetiradas([_origem, _cadastrada], LugarDaBanca.Fase).Should().Equal(_origem.Chave);
    }

    private void RetirarAOrigem(List<IdentidadeDaBanca> existentes)
    {
        BancaRetirada retirada = new(LugarDaBanca.Fase, "fase", _origem.Chave, _origem.Id, "/bancas");
        new PlanoDaRetificacao(new([], []), null) { NumeroDaVersaoNova = 3, BancasRetiradas = [retirada] }.RetirarBancas(existentes);
    }
}
