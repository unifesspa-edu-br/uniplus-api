namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class CpfDoCertificadoTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>
{
    private const string ResponsavelPorEmpresa = "2.16.76.1.3.4";
    private const string Dados = NomeAlternativoBuilder.DadosDaPessoa;
    private const string Nascimento = "01011990";
    private const string AteOCpf = Nascimento + CertificadoBuilder.Cpf;
    private const string DepoisDoCpfMenosUm = "0000000000000000000000000";

    [Theory(DisplayName = "O CPF é lido das posições 9 a 19 do campo da pessoa, nos três tipos de texto")]
    [InlineData(UniversalTagNumber.OctetString)]
    [InlineData(UniversalTagNumber.PrintableString)]
    [InlineData(UniversalTagNumber.UTF8String)]
    public void CampoDaPessoa_TrazOCpf(UniversalTagNumber tipo) =>
        Ler(new NomeAlternativoBuilder().ComPessoa(tipo: tipo))!.Valor.Should().Be(CertificadoBuilder.Cpf);

    [Theory(DisplayName = "O que vem depois dos 45 dígitos é ignorado, até 64 caracteres no total")]
    [InlineData("SSPPABR")]
    [InlineData("9")]
    [InlineData("ORGAO EXPEDIDOR DE0")]
    public void DepoisDosDigitos_EIgnorado(string complemento) =>
        Ler(new NomeAlternativoBuilder().ComPessoa(Dados + complemento))!.Valor.Should().Be(CertificadoBuilder.Cpf);

    [Fact(DisplayName = "Os outros campos do nome alternativo não atrapalham a leitura")]
    public void OutrosCampos_SaoIgnorados() =>
        Ler(new NomeAlternativoBuilder().ComCampo("2.16.76.1.3.5", "000000000000").ComPessoa())!
            .Valor.Should().Be(CertificadoBuilder.Cpf);

    [Fact(DisplayName = "Sem nome alternativo no certificado, não há CPF")]
    public void SemNomeAlternativo_SemCpf() => Ler(autoridade.CertificadoDePessoa().SemNomeAlternativo()).Should().BeNull();

    [Fact(DisplayName = "Nome alternativo só com e-mail não traz CPF")]
    public void SoComEmail_SemCpf()
    {
        SubjectAlternativeNameBuilder nomes = new();
        nomes.AddEmailAddress("pessoa@exemplo.test");

        Ler(autoridade.CertificadoDePessoa().ComNomeAlternativo(nomes.Build())).Should().BeNull();
    }

    [Fact(DisplayName = "O campo só do responsável por empresa não conta como CPF da pessoa")]
    public void SoOResponsavelPorEmpresa_SemCpf() =>
        Ler(new NomeAlternativoBuilder().ComCampo(ResponsavelPorEmpresa, Dados)).Should().BeNull();

    [Fact(DisplayName = "O campo da pessoa repetido, mesmo com o mesmo CPF, não traz CPF")]
    public void CampoRepetido_SemCpf() => Ler(new NomeAlternativoBuilder().ComPessoa().ComPessoa()).Should().BeNull();

    [Fact(DisplayName = "Duas extensões de nome alternativo, cada uma com o campo da pessoa, não trazem CPF")]
    public void DuasExtensoesDeNomeAlternativo_SemCpf()
    {
        // O .NET não emite extensão repetida: a segunda sai como nome alternativo do emissor e tem o identificador trocado.
        using X509Certificate2 emitido = autoridade.CertificadoDePessoa()
            .ComExtensao("2.5.29.18", NomeAlternativoBuilder.DaPessoa().RawData).Build();
        byte[] bytes = emitido.RawData;
        bytes[bytes.AsSpan().IndexOf((ReadOnlySpan<byte>)[0x06, 0x03, 0x55, 0x1D, 0x12]) + 4] = 0x11;
        using X509Certificate2 certificado = X509CertificateLoader.LoadCertificate(bytes);

        certificado.Extensions.Count(static e => e.Oid!.Value == "2.5.29.17").Should().Be(2);
        CpfDoCertificado.Ler(certificado).Should().BeNull();
    }

    [Theory(DisplayName = "O campo fora do tamanho, com algo que não é dígito nos 45 primeiros ou com CPF inválido não traz CPF")]
    [InlineData("")]
    [InlineData(AteOCpf)]
    [InlineData(AteOCpf + DepoisDoCpfMenosUm)]
    [InlineData(Dados + "ORGAO EXPEDIDOR DE00")]
    [InlineData(AteOCpf + DepoisDoCpfMenosUm + "A")]
    [InlineData(AteOCpf + DepoisDoCpfMenosUm + "SSPPABR")]
    [InlineData(Nascimento + "12345678900" + DepoisDoCpfMenosUm + "0")]
    [InlineData(Nascimento + "00000000000" + DepoisDoCpfMenosUm + "0")]
    public void ValorForaDaRegra_SemCpf(string dados) => Ler(new NomeAlternativoBuilder().ComPessoa(dados)).Should().BeNull();

    [Theory(DisplayName = "O campo com um elemento além dos previstos não traz CPF")]
    [InlineData(nameof(LugarDaSobra.DepoisDoTexto))]
    [InlineData(nameof(LugarDaSobra.DepoisDoValor))]
    [InlineData(nameof(LugarDaSobra.DepoisDosNomes))]
    public void ElementoAMais_SemCpf(string lugar) =>
        Ler(new NomeAlternativoBuilder().ComPessoa().ComSobra(Enum.Parse<LugarDaSobra>(lugar))).Should().BeNull();

    [Fact(DisplayName = "O campo em outro tipo de texto não traz CPF")]
    public void OutroTipoDeTexto_SemCpf() =>
        Ler(new NomeAlternativoBuilder().ComPessoa(tipo: UniversalTagNumber.IA5String)).Should().BeNull();

    [Fact(DisplayName = "Nome alternativo ilegível não traz CPF nem lança exceção")]
    public void NomeAlternativoIlegivel_SemCpf() =>
        Ler(autoridade.CertificadoDePessoa().ComExtensao("2.5.29.17", [0x30, 0x05, 0xA0])).Should().BeNull();

    [Fact(DisplayName = "O texto do CPF lido sai mascarado")]
    public void TextoDoCpf_SaiMascarado() =>
        Ler(new NomeAlternativoBuilder().ComPessoa())!.ToString()
            .Should().Be($"***.{CertificadoBuilder.Cpf[3..6]}.{CertificadoBuilder.Cpf[6..9]}-**");

    private Cpf? Ler(NomeAlternativoBuilder nomeAlternativo) =>
        Ler(autoridade.CertificadoDePessoa().ComNomeAlternativo(nomeAlternativo.Build()));

    private static Cpf? Ler(CertificadoBuilder pessoa)
    {
        using X509Certificate2 certificado = pessoa.Build();

        return CpfDoCertificado.Ler(certificado);
    }
}
