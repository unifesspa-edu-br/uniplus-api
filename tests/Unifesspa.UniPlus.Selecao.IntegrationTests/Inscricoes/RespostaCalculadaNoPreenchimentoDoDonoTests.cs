namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>A resposta calculada no envio fica no preenchimento do formulário dono dela, escolhido na publicação.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RespostaCalculadaNoPreenchimentoDoDonoTests
{
    private const string FormularioDono = "COMPLEMENTO";

    private const string PreenchimentoDaResposta = """
        SELECT p.formulario_codigo
        FROM selecao.respostas_da_inscricao r
        JOIN selecao.preenchimentos_do_formulario p ON p.id = r.preenchimento_id
        WHERE r.inscricao_id = @id AND r.codigo_do_dado = 'FAIXA_ETARIA' AND r.origem = 'CALCULADA'
        """;

    private readonly CenarioDaInscricaoGravada _cenario;

    public RespostaCalculadaNoPreenchimentoDoDonoTests(InscricaoDbFixture fixture) => _cenario = new CenarioDaInscricaoGravada(fixture);

    [Fact(DisplayName = "O envio grava a resposta calculada no preenchimento do formulário dono dela")]
    public async Task Submeter_RespostaCalculada_FicaNoPreenchimentoDoFormularioDono()
    {
        Inscricao original = NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7());
        Enviar(original, "000654", new ConteudoDoEnvio
        {
            Respostas = Respostas(("DATA_NASCIMENTO", "2001-03-09")),
            Derivados = Respostas(("FAIXA_ETARIA", 25)),
            Admitidas = Admitidas with { Formularios = ComODonoDaFaixaEtaria() },
        }).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(original);

        List<string> formularios = await _cenario.ConsultarAsync(PreenchimentoDaResposta, original.Id, static leitor => leitor.GetString(0));

        formularios.Should().Equal(FormularioDono);
    }

    private static FormulariosDasRespostas ComODonoDaFaixaEtaria() => new(
        Admitidas.Definicoes.Keys.Concat(Admitidas.DoNivelSuperior).Concat(DefinicoesDosDerivados.Keys).Distinct(StringComparer.Ordinal)
            .Select(static dado => KeyValuePair.Create(dado, dado == "FAIXA_ETARIA" ? FormularioDono : "INSCRICAO")),
        Admitidas.SubitensPorGrupo.Keys.Select(static grupo => KeyValuePair.Create(grupo, "INSCRICAO")),
        [KeyValuePair.Create("INSCRICAO", "INSCRICAO"), KeyValuePair.Create(FormularioDono, "INSCRICAO")]);
}
