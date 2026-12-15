namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CadastroDaPessoaParaAssinarTests
{
    [Fact]
    public void Cadastrar_DadosValidos_NasceAtivaComAceitePendenteESemConta()
    {
        PessoaCadastradaParaAssinar pessoa = PessoaDeTeste.Nova();

        pessoa.Situacao.Should().Be(SituacaoDoCadastroDeAssinante.Ativa);
        pessoa.Aceite.RevisaoAtual.Should().Be(1);
        pessoa.Aceite.RevisaoConfirmada.Should().Be(0);
        pessoa.Aceite.ContaVinculada.Should().BeFalse();
        pessoa.AceitePendente.Should().BeTrue();
        pessoa.AceiteVigente.Should().BeFalse();
        pessoa.PodeSerEscolhida.Should().BeFalse();
        pessoa.VersaoDoCadastro.Should().Be(1);
        pessoa.ReferenciaDoConvite.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Cadastrar_NomeComEspacosNasPontas_GuardaONomeAparado()
    {
        PessoaCadastradaParaAssinar pessoa = Cadastrar("  Fulana de Tal  ", PessoaDeTeste.UnidadeA).ValorEsperado();

        pessoa.Nome.Should().Be("Fulana de Tal");
    }

    [Fact]
    public void Cadastrar_DuasPessoas_TemReferenciasDeConviteDiferentes()
    {
        PessoaDeTeste.Nova().ReferenciaDoConvite.Should().NotBe(PessoaDeTeste.Nova().ReferenciaDoConvite);
    }

    [Fact]
    public void Cadastrar_NomeEUnidadeInvalidos_AcumulaAsDuasRecusas()
    {
        Result<PessoaCadastradaParaAssinar> resultado = Cadastrar(" ", Guid.Empty);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            CadastroDeAssinantesErrorCodes.NomeObrigatorio,
            CadastroDeAssinantesErrorCodes.UnidadeObrigatoria);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void Cadastrar_NomeNoLimiteDeTamanho_AceitaAteDuzentosCaracteres(int tamanho, bool aceito)
    {
        Cadastrar(new string('a', tamanho), PessoaDeTeste.UnidadeA).IsSuccess.Should().Be(aceito);
    }

    [Fact]
    public void Telefone_AusenteOuSemDdd_NaoCriaOValorEPorIssoNaoHaCadastroSemTelefone()
    {
        Telefone.Criar(null).IsFailure.Should().BeTrue();
        Telefone.Criar("123").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Cadastrar_RecusaDeNome_NaoRepeteDadosDaPessoaNaMensagem()
    {
        Result<PessoaCadastradaParaAssinar> resultado = Cadastrar(new string('x', 201), Guid.Empty);

        TextoDasRecusas(resultado).Should().NotContain(PessoaDeTeste.CpfDaPessoa)
            .And.NotContain(PessoaDeTeste.EmailDaPessoa)
            .And.NotContain(PessoaDeTeste.TelefoneDaPessoa)
            .And.NotContain("xxxxx");
    }

    private static Result<PessoaCadastradaParaAssinar> Cadastrar(string? nome, Guid unidadeId) =>
        PessoaCadastradaParaAssinar.Cadastrar(
            nome,
            Cpf.Criar(PessoaDeTeste.CpfDaPessoa).ValorEsperado(),
            Email.Criar(PessoaDeTeste.EmailDaPessoa).ValorEsperado(),
            Telefone.Criar(PessoaDeTeste.TelefoneDaPessoa).ValorEsperado(),
            unidadeId, Guid.CreateVersion7());

    private static string TextoDasRecusas(Result<PessoaCadastradaParaAssinar> resultado) =>
        string.Join(" ", resultado.Errors.Select(e => e.Error.Message));
}
