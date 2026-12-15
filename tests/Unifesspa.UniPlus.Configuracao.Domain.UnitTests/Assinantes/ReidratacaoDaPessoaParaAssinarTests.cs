namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

public sealed class ReidratacaoDaPessoaParaAssinarTests
{
    [Fact(DisplayName = "Reidratar devolve a pessoa com os mesmos dados que foram lidos dela")]
    public void Reidratar_PessoaComAceiteConfirmado_DevolveOMesmoEstado()
    {
        PessoaCadastradaParaAssinar original = PessoaDeTeste.ComAceiteConfirmado();
        original.RegistrarAvisoDeAceite(Guid.NewGuid());

        PessoaCadastradaParaAssinar reidratada = PessoaCadastradaParaAssinar.Reidratar(Gravada(original, null));

        reidratada.Should().BeEquivalentTo(original, o => o.Excluding(p => p.DomainEvents));
    }

    [Fact(DisplayName = "Reidratar conserva a exclusão lógica")]
    public void Reidratar_PessoaRemovida_ConservaAExclusao()
    {
        PessoaCadastradaParaAssinar original = PessoaDeTeste.Nova();
        CarimbosDaPessoaGravada carimbos = new(PessoaDeTeste.Instante, null, "gestor", null, PessoaDeTeste.Instante, "gestor");

        PessoaCadastradaParaAssinar reidratada = PessoaCadastradaParaAssinar.Reidratar(Gravada(original, carimbos));

        reidratada.IsDeleted.Should().BeTrue();
        reidratada.DeletedBy.Should().Be("gestor");
        reidratada.DeletedAt.Should().Be(PessoaDeTeste.Instante);
        reidratada.CreatedBy.Should().Be("gestor");
    }

    [Fact(DisplayName = "Reidratar não refaz transição: pessoa já pendente continua com a revisão gravada")]
    public void Reidratar_AceitePendenteGravado_NaoSomaRevisao()
    {
        PessoaCadastradaParaAssinar original = PessoaDeTeste.ComAceiteConfirmado();
        original.Transferir(PessoaDeTeste.UnidadeB);

        PessoaCadastradaParaAssinar reidratada = PessoaCadastradaParaAssinar.Reidratar(Gravada(original, null));

        reidratada.Aceite.RevisaoAtual.Should().Be(original.Aceite.RevisaoAtual);
        reidratada.AceitePendente.Should().BeTrue();
        reidratada.VersaoDoCadastro.Should().Be(original.VersaoDoCadastro);
    }

    [Fact(DisplayName = "Registrar o aviso guarda o pedido e soma uma versão; encerrar o esquece sem mudar a versão")]
    public void AvisoDeAceite_RegistrarEEncerrar_GuardaEEsquece()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();
        Guid pedido = Guid.NewGuid();
        int versaoInicial = pessoa.VersaoDoCadastro;

        pessoa.RegistrarAvisoDeAceite(pedido);

        pessoa.AvisoDeAceiteEmAberto.Should().Be(pedido);
        pessoa.VersaoDoCadastro.Should().Be(versaoInicial + 1);

        pessoa.EncerrarAvisoDeAceite();

        pessoa.AvisoDeAceiteEmAberto.Should().BeNull();
        pessoa.VersaoDoCadastro.Should().Be(versaoInicial + 1);
    }

    [Theory(DisplayName = "A recusa do nome informado aponta o campo para nome vazio e some para nome válido")]
    [InlineData(null, true)]
    [InlineData("   ", true)]
    [InlineData("Fulana de Tal", false)]
    public void RecusaDoNomeInformado_ApontaSoNomeInvalido(string? nome, bool recusa)
    {
        (PessoaCadastradaParaAssinar.RecusaDoNomeInformado(nome) is not null).Should().Be(recusa);
    }

    private static PessoaCadastradaGravada Gravada(PessoaCadastradaParaAssinar p, CarimbosDaPessoaGravada? carimbos) =>
        new(
            p.Id, p.Nome, p.Cpf, p.Email, p.Telefone, p.UnidadeId, p.Situacao, p.ReferenciaDoConvite,
            AceiteDoPapelDeAssinante.Reidratar(
                p.Aceite.RevisaoAtual, p.Aceite.RevisaoConfirmada, p.Aceite.PrimeiroAceiteEm, p.Aceite.UltimoAceiteEm,
                p.Aceite.ContaEmissor, p.Aceite.ContaCodigo),
            p.VersaoDoCadastro, p.AvisoDeAceiteEmAberto,
            carimbos ?? new CarimbosDaPessoaGravada(p.CreatedAt, p.UpdatedAt, p.CreatedBy, p.UpdatedBy, null, null));
}
