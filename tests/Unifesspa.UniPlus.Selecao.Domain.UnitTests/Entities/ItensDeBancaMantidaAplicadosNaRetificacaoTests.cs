namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class ItensDeBancaMantidaAplicadosNaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AplicarDocumentoDaRetificacao_ItensAlterados_ReconciliaEPreservaDemaisDados(bool naEtapa)
    {
        ProcessoSeletivo processo = ProcessoComBancas();
        IdentidadeDaBanca alterada = processo.IdentidadesDasBancas.Single(b => b.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase));
        IdentidadeDaBanca mantida = processo.IdentidadesDasBancas.Single(b => b.Id != alterada.Id);
        PrepararItens(alterada);
        PrepararItens(mantida);
        ItemDeConferencia primeiro = alterada.ItensDeConferencia.Single(i => i.Chave == Chave("primeiro"));
        ItemDeConferencia segundo = alterada.ItensDeConferencia.Single(i => i.Chave == Chave("segundo"));
        ItemDeConferencia itemMantido = mantida.ItensDeConferencia.Single(i => i.Chave == Chave("primeiro"));
        RegraDeDeliberacao? regra = Regra(processo, naEtapa);
        (Guid Primeiro, Guid Segundo) identidadesAntes = (primeiro.Id, segundo.Id);
        Aplicar(processo, Bancas(processo, alterada, naEtapa));
        ConferirItensAlterados(alterada, primeiro, segundo, identidadesAntes);
        ConferirBancaMantidaIntacta(mantida, itemMantido);
        Regra(processo, naEtapa).Should().BeSameAs(regra);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AplicarDocumentoDaRetificacao_SomenteModalidades_PreservaOrdemDosItens(bool naEtapa)
    {
        ProcessoSeletivo processo = ProcessoComBancas();
        IdentidadeDaBanca banca = processo.IdentidadesDasBancas.Single(b => b.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase));
        IdentidadesDasBancasDeTeste.PrepararItensForaDeOrdem(banca);
        string lugar = naEtapa ? processo.Etapas[0].Chave.Valor : processo.CronogramaFases[0].Chave.Valor;
        BancasMantidasLidas bancas = Bancas(processo, banca, naEtapa) with
        { Itens = [], Modalidades = [new(banca.Lugar, lugar, banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())])] };
        Aplicar(processo, bancas);
        banca.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Posicao))
            .Should().Equal(("a", 1), ("b", 2), ("c", 3));
    }

    private static void ConferirBancaMantidaIntacta(IdentidadeDaBanca mantida, ItemDeConferencia itemMantido)
    {
        mantida.ItensDeConferencia.Single(i => i.Chave == Chave("primeiro")).Should().BeSameAs(itemMantido);
        itemMantido.Texto.Should().Be("Primeiro");
    }

    private static void ConferirItensAlterados(IdentidadeDaBanca banca, ItemDeConferencia primeiro, ItemDeConferencia segundo,
        (Guid Primeiro, Guid Segundo) identidadesAntes)
    {
        banca.ItensDeConferencia.Should().Equal(segundo, primeiro);
        banca.ItensDeConferencia.Single(i => i.Chave == Chave("primeiro")).Id.Should().Be(identidadesAntes.Primeiro);
        banca.ItensDeConferencia.Single(i => i.Chave == Chave("segundo")).Id.Should().Be(identidadesAntes.Segundo);
        primeiro.Texto.Should().Be("Texto atualizado");
        primeiro.Posicao.Should().Be(2);
        segundo.Posicao.Should().Be(1);
        banca.FiltroDeModalidadesDeclarado.Should().BeTrue();
        banca.ModalidadesDaConvocacao.Select(m => m.Codigo).Should().Equal("AC");
    }

    private static RegraDeDeliberacao? Regra(ProcessoSeletivo processo, bool naEtapa) => naEtapa
        ? processo.Etapas[0].Bancas.Single().RegraDeDeliberacao : processo.CronogramaFases[0].BancasRequeridas.Single().RegraDeDeliberacao;

    private static ProcessoSeletivo ProcessoComBancas()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        processo.CronogramaFases[0].BancasRequeridas.Single().RetificarRegraDeDeliberacao(BancasDeTeste.Regra());
        processo.Etapas[0].DefinirBancas([BancaDaEtapa.Criar(Chave("etapa"), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra())]);
        Aplicar(processo, null);
        return processo;
    }

    private static void PrepararItens(IdentidadeDaBanca banca)
    {
        banca.ConciliarDeclaracao(new(banca.Chave,
            [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())], [Item("segundo", "Segundo", 1), Item("primeiro", "Primeiro", 2)]));
        banca.ItensDeConferencia.Single(i => i.Chave == Chave("primeiro")).Assumir(Item("primeiro", "Primeiro", 1));
        banca.ItensDeConferencia.Single(i => i.Chave == Chave("segundo")).Assumir(Item("segundo", "Segundo", 2));
    }

    private static BancasMantidasLidas Bancas(ProcessoSeletivo processo, IdentidadeDaBanca banca, bool naEtapa) => new(
        new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>>(), new Dictionary<string, IReadOnlyList<RegraLidaDaBanca>>(), OrigemNoDocumento.Identidade)
    {
        Itens = [new(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, naEtapa ? processo.Etapas[0].Chave.Valor : processo.CronogramaFases[0].Chave.Valor,
            banca.Chave, [Item("segundo", "Segundo", 1), Item("primeiro", "Texto atualizado", 2)])],
    };

    private static ItemDeConferencia Item(string chave, string texto, int posicao) => ItemDeConferencia.Criar(Chave(chave), texto, posicao);

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value;

    private static void Aplicar(ProcessoSeletivo processo, BancasMantidasLidas? bancas) =>
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null) { BancasMantidas = bancas }).IsSuccess.Should().BeTrue();
}
