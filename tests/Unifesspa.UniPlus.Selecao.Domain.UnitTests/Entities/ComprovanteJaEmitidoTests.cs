namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O comprovante emitido sem os números de documento das ocorrências de grupo: o conteúdo gravado não muda, e por isso o código
/// de verificação dele é um valor fixo, com e sem área cifrada.
/// </summary>
public sealed class ComprovanteJaEmitidoTests
{
    private static readonly Guid Oferta = Guid.Parse("01a12693-0000-7000-8000-0000000000aa");

    [Theory]
    [InlineData(true, "ea93dec99f9f685fe08fa7893a353bb7890add087660e273fe352e761b774d9b")]
    [InlineData(false, "d37176ae8c7d02cf8a04ed8831691e3002ec4a30164145bdbae89bbb078041f1")]
    public void IntegridadeConfere_ComprovanteJaEmitido_MantemOCodigoDeVerificacao(bool comAreaCifrada, string codigo)
    {
        ComprovanteInscricao comprovante = Emitir(comAreaCifrada);

        comprovante.HashIntegridade.Should().Be(codigo);
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    [Theory(DisplayName = "A leitura do comprovante já emitido devolve o que ele gravou, com e sem área cifrada")]
    [InlineData(true)]
    [InlineData(false)]
    public void Leitura_ComprovanteJaEmitido_DevolveOQueFoiGravado(bool comAreaCifrada)
    {
        ComprovanteInscricao comprovante = Emitir(comAreaCifrada);

        comprovante.NumerosDeDocumentoDasOcorrencias().Should().BeEmpty();
        comprovante.GruposComNumerosDeDocumento().Should().BeEquivalentTo(comprovante.Grupos);
        comprovante.TodasAsRespostas().Keys.Should().BeEquivalentTo(
            comAreaCifrada ? ["APELIDO", "RG_NUMERO", "IDENTIDADE_GENERO"] : new[] { "APELIDO" });
        comprovante.RespostasDaUnidade().Keys.Should().BeEquivalentTo(comAreaCifrada ? ["APELIDO", "IDENTIDADE_GENERO"] : new[] { "APELIDO" });
    }

    // O CPF em claro na ocorrência é o de um familiar cujo campo o cadastro não classificava como número de documento.
    private static ComprovanteInscricao Emitir(bool comAreaCifrada)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        {
            ["COMPOSICAO_FAMILIAR"] = [new OcorrenciaDeGrupoInscricao("membro-1", Valores(
                ("PARENTESCO_MEMBRO_FAMILIA", "MAE"), ("CPF_MEMBRO_FAMILIA", PersonasDeTeste.KevinCarvalho.Valor)))],
        };
        Dictionary<string, JsonElement> sensiveis = comAreaCifrada
            ? Valores(("RG_NUMERO", "RG de teste"), ("IDENTIDADE_GENERO", "PESSOA_CIS"))
            : [];
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(Oferta, null), Valores(("APELIDO", "Nanda")), grupos, []).ComRespostasSensiveis(sensiveis);

        return ComprovanteInscricao.Emitir(Guid.CreateVersion7(), "00000001", new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero),
            preenchimento, new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(null, null));
    }

    private static Dictionary<string, JsonElement> Valores(params (string Dado, string Valor)[] valores) =>
        valores.ToDictionary(static v => v.Dado, static v => JsonSerializer.SerializeToElement(v.Valor), StringComparer.Ordinal);
}
