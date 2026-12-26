namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os números de documento das ocorrências de grupo na área cifrada do comprovante: voltam cada um à sua ocorrência, ficam fora
/// das respostas da unidade, e o código de verificação cobre quais existem, nunca os valores.
/// </summary>
public sealed class ComprovanteDosGruposTests
{
    private const string Cpf = "CPF_DO_MEMBRO";

    private static readonly string CpfDaMae = PersonasDeTeste.KevinCarvalho.Valor;
    private static readonly string CpfDoIrmao = PersonasDeTeste.ErickIsaacRamos.Valor;
    private static readonly Guid Inscricao = Guid.CreateVersion7();

    [Fact(DisplayName = "Cada número volta à ocorrência e ao grupo em que foi informado")]
    public void GruposComNumerosDeDocumento_CadaNumeroNaSuaOcorrencia()
    {
        ComprovanteInscricao comprovante = Emitir(
            ("FAMILIA/a/CPF_DO_MEMBRO", CpfDaMae), ("FAMILIA/A/CPF_DO_MEMBRO", CpfDoIrmao), ("DEPENDENTES/a/CPF_DO_MEMBRO", "dependente"));

        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = comprovante.GruposComNumerosDeDocumento();

        Numeros(grupos["FAMILIA"]).Should().Equal(("a", CpfDaMae), ("A", CpfDoIrmao), ("sem-numero", null));
        Numeros(grupos["DEPENDENTES"]).Should().Equal(("a", "dependente"));
        grupos["FAMILIA"][0].Respostas["PARENTESCO_MEMBRO_FAMILIA"].GetString().Should().Be("IRMAO");
        comprovante.Grupos["FAMILIA"].Should().OnlyContain(static o => !o.Respostas.ContainsKey(Cpf));
    }

    [Fact(DisplayName = "O número de ocorrência não entra nas respostas de nível superior, nem do dono nem da unidade")]
    public void TodasAsRespostas_NaoIncluiNumeroDeOcorrencia()
    {
        ComprovanteInscricao comprovante = Emitir(("FAMILIA/a/CPF_DO_MEMBRO", CpfDaMae), ("RG_NUMERO", "RG de teste"));

        comprovante.TodasAsRespostas().Keys.Should().BeEquivalentTo("APELIDO", "RG_NUMERO");
        comprovante.RespostasDaUnidade().Keys.Should().BeEquivalentTo("APELIDO");
        comprovante.NumerosDeDocumentoDasOcorrencias().Should().ContainSingle()
            .Which.Key.Should().Be(new CodigoDoDadoNaOcorrencia("FAMILIA", "a", Cpf));
    }

    [Fact(DisplayName = "O código de verificação cobre quais dados protegidos cada ocorrência tem, e nunca os valores")]
    public void HashIntegridade_CobreOsCodigosDaOcorrenciaENaoOsValores()
    {
        string daMae = Emitir(("FAMILIA/a/CPF_DO_MEMBRO", CpfDaMae)).HashIntegridade;

        Emitir(("FAMILIA/a/CPF_DO_MEMBRO", CpfDoIrmao)).HashIntegridade.Should().Be(daMae);
        Emitir(("FAMILIA/A/CPF_DO_MEMBRO", CpfDaMae)).HashIntegridade.Should().NotBe(daMae);
        Emitir(("DEPENDENTES/a/CPF_DO_MEMBRO", CpfDaMae)).HashIntegridade.Should().NotBe(daMae);
        Emitir().HashIntegridade.Should().NotBe(daMae);
    }

    [Fact(DisplayName = "A área cifrada sem o número de um familiar faz a integridade acusar")]
    public void IntegridadeConfere_NumeroDeOcorrenciaRetirado_Acusa()
    {
        ComprovanteInscricao comprovante = Emitir(("FAMILIA/a/CPF_DO_MEMBRO", CpfDaMae), ("FAMILIA/A/CPF_DO_MEMBRO", CpfDoIrmao));
        comprovante.IntegridadeConfere().Should().BeTrue();

        comprovante.RestaurarSensiveis(Valores(("FAMILIA/a/CPF_DO_MEMBRO", CpfDaMae)));

        comprovante.IntegridadeConfere().Should().BeFalse();
    }

    private static IEnumerable<(string, string?)> Numeros(IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias) =>
        ocorrencias.Select(static o => (o.Id, o.Respostas.TryGetValue(Cpf, out JsonElement cpf) ? cpf.GetString() : null));

    private static ComprovanteInscricao Emitir(params (string Codigo, string Valor)[] cifradas)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        {
            ["FAMILIA"] = [Membro("a"), Membro("A"), Membro("sem-numero")],
            ["DEPENDENTES"] = [Membro("a")],
        };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), Valores(("APELIDO", "Nanda")), grupos, []).ComRespostasSensiveis(Valores(cifradas));

        return ComprovanteInscricao.Emitir(Inscricao, "00000001", new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero),
            preenchimento, new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(null, null));
    }

    private static OcorrenciaDeGrupoInscricao Membro(string id) => new(id, Valores(("PARENTESCO_MEMBRO_FAMILIA", "IRMAO")));

    private static Dictionary<string, JsonElement> Valores(params (string Dado, string Valor)[] valores) =>
        valores.ToDictionary(static v => v.Dado, static v => JsonSerializer.SerializeToElement(v.Valor), StringComparer.Ordinal);
}
