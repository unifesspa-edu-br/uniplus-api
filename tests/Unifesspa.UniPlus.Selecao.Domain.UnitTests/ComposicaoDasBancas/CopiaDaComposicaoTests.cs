namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CopiaDaComposicaoTests
{
    private static readonly DateTimeOffset Inicio = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Agora = Inicio.AddDays(5);

    private static readonly Guid Origem = Guid.CreateVersion7();

    [Fact(DisplayName = "A cópia leva quem compõe a banca, com a mesma função e o mesmo período, e deixa de fora quem já saiu")]
    public void CopiarPara_LevaQuemCompoeABanca()
    {
        IReadOnlyList<DesignacaoNaBanca> copias = Composicao().CopiarPara(Guid.CreateVersion7(), Agora);

        copias.Select(static copia => (copia.Pessoa.ContaId, copia.FuncaoNaBanca, copia.Titularidade, copia.VigenteDe, copia.VigenteAte)).Should().BeEquivalentTo(
            [
                ("presidencia", FuncaoNaBanca.Presidencia, TitularidadeNaBanca.Titular, Inicio, (DateTimeOffset?)null),
                ("suplente", FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente, Inicio, Inicio.AddDays(30)),
            ]);
    }

    [Fact(DisplayName = "As pessoas copiadas ficam por confirmar na banca nova, mesmo as já designadas na de origem")]
    public void CopiarPara_DeixaPorConfirmar()
    {
        Guid nova = Guid.CreateVersion7();
        ComposicaoDaBanca composicao = Composicao();

        IReadOnlyList<DesignacaoNaBanca> copias = composicao.CopiarPara(nova, Agora);

        copias.Should().NotBeEmpty().And.OnlyContain(copia => copia.BancaId == nova && !copia.FoiDesignada && copia.PortariaId == null);
        copias.Select(static copia => copia.Id).Should().NotIntersectWith(composicao.Designacoes.Select(static designacao => designacao.Id));
    }

    // A presidência já designada, um suplente por confirmar e uma pessoa cuja designação foi revogada.
    private static ComposicaoDaBanca Composicao()
    {
        DesignacaoNaBanca presidencia = Nova("presidencia", FuncaoNaBanca.Presidencia, TitularidadeNaBanca.Titular);
        Designar(presidencia);
        DesignacaoNaBanca revogada = Nova("revogada", FuncaoNaBanca.Integrante, TitularidadeNaBanca.Titular);
        Designar(revogada);
        revogada.Revogar(Autora, Inicio.AddDays(1)).IsSuccess.Should().BeTrue();
        return new(Origem, [presidencia, Nova("suplente", FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente, Inicio.AddDays(30)), revogada], []);
    }

    private static PessoaDaBanca Autora => new("emissor", "autora");

    private static DesignacaoNaBanca Nova(
        string conta, FuncaoNaBanca funcao, TitularidadeNaBanca titularidade, DateTimeOffset? fim = null) =>
        DesignacaoNaBanca.Criar(Origem, new("emissor", conta), titularidade, funcao, Inicio, fim);

    private static void Designar(DesignacaoNaBanca designacao) =>
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Autora, Inicio);
}
