namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.DTOs;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class InscricaoDtoCpfMascaradoTests
{
    private static readonly Dictionary<string, DefinicaoDaResposta> Definicoes = new(StringComparer.Ordinal)
    {
        ["CPF"] = new(TipoDoValorDeResposta.Texto, false, true, "CPF"),
        ["MEMBRO"] = new(TipoDoValorDeResposta.Texto, false, true, "CPF"),
        ["LIVRE"] = new(TipoDoValorDeResposta.Texto, false, false, "LIVRE"),
    };

    private static RespostasAdmitidas Admitidas => new(Definicoes, new HashSet<string>(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), new HashSet<Guid>(), new Dictionary<TermoNoFormulario, TermoAdmitido>());

    private static Inscricao Criar(bool comCpf = true)
    {
        Inscricao inicial = Inscricao.Iniciar(Guid.NewGuid(), PersonasDeTeste.FernandaDrumond, "conta", "emissor", Guid.NewGuid()).Value!;
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { ["LIVRE"] = JsonSerializer.SerializeToElement("12345678901") };
        if (comCpf) respostas["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor);
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas,
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal)
            {
                ["FAMILIA"] = [new("membro", new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["MEMBRO"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor) })],
            }, []);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(inicial.Formulario.VersaoFormularioId, preenchimento,
            new Dictionary<string, JsonElement>(StringComparer.Ordinal), new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal));
        return Inscricao.Reidratar(inicial.Id, inicial.ProcessoSeletivoId, inicial.Titular, inicial.Estado, formulario, 1, new(DateTimeOffset.UnixEpoch, null));
    }

    private static InscricaoDto Projetar(Inscricao inscricao) => InscricaoDto.De(inscricao, ExemplosDoContratoDeInscricao.Inscricao.Avaliacao, Admitidas, []);

    [Fact]
    public void De_CpfDoTitularEDoMembro_MascaraAmbos()
    {
        InscricaoDto dto = Projetar(Criar());
        dto.Formulario.Respostas["CPF"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
        dto.Formulario.Grupos["FAMILIA"][0].Respostas!["MEMBRO"].GetString().Should().Be(PersonasDeTeste.KevinCarvalho.Mascarado);
    }

    [Fact]
    public void De_TextoLivreDeOnzeDigitos_PreservaValor()
    {
        Projetar(Criar()).Formulario.Respostas["LIVRE"].GetString().Should().Be("12345678901");
    }

    [Fact]
    public void De_InscricaoProjetada_NaoAlteraAgregado()
    {
        Inscricao inscricao = Criar();
        Projetar(inscricao);
        inscricao.Formulario.Preenchimento.Respostas["CPF"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        inscricao.Formulario.Preenchimento.Grupos["FAMILIA"][0].Respostas["MEMBRO"].GetString().Should().Be(PersonasDeTeste.KevinCarvalho.Valor);
    }

    [Fact]
    public void De_Serializacao_NaoExpoeCpfDoTitular()
    {
        string json = JsonSerializer.Serialize(Projetar(Criar()));
        json.Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
        json.Should().NotContain(PersonasDeTeste.FernandaDrumond.Formatado);
        json.Should().NotContain(PersonasDeTeste.KevinCarvalho.Valor);
        json.Should().NotContain(PersonasDeTeste.KevinCarvalho.Formatado);
    }

    [Fact]
    public void De_CpfAusente_NaoAcrescentaChave()
    {
        Projetar(Criar(false)).Formulario.Respostas.Should().NotContainKey("CPF");
    }
}
