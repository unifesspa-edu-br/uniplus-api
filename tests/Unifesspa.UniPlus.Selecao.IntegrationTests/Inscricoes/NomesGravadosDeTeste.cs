namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

internal sealed class NomesGravadosDeTeste(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    public async Task<Guid> GravarAsync(Guid processo, PersonasDeTeste.PessoaFicticia pessoa, bool cifrado,
        bool? desejaSocial = null, bool incluirSocial = false, bool incluirNome = true, Guid? versaoFormulario = null)
    {
        Inscricao inscricao = NovaInscricao(Cpf.Criar(pessoa.Cpf).Value!, processo, pessoa.Cpf, versaoFormulario: versaoFormulario);
        Dictionary<string, JsonElement> respostas = Respostas();
        if (incluirNome) respostas.Add("NOME", System.Text.Json.JsonSerializer.SerializeToElement(pessoa.Nome));
        if (incluirSocial) respostas.Add("NOME_SOCIAL", System.Text.Json.JsonSerializer.SerializeToElement("Ariel Drumond"));
        if (desejaSocial.HasValue) respostas.Add("DESEJA_NOME_SOCIAL", System.Text.Json.JsonSerializer.SerializeToElement(desejaSocial.Value));
        Result<ComprovanteInscricao> envio = Enviar(inscricao, $"UNI-{inscricao.Id.ToString("N")[^8..]}", new ConteudoDoEnvio
        {
            Respostas = respostas,
            Admitidas = Admitidas(pessoa.Nome, cifrado),
        });
        envio.IsSuccess.Should().BeTrue(string.Join("; ", envio.Errors.Select(static e => e.Field + ":" + e.Error.Code)));
        await _cenario.GravarAsync(inscricao);
        return inscricao.Id;
    }

    internal static Dictionary<string, DefinicaoDaResposta> DefinicoesDosNomes(bool cifrado) => new(DefinicoesDasRespostas, StringComparer.Ordinal)
    {
        ["NOME"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: cifrado),
        ["NOME_SOCIAL"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: cifrado),
    };

    private static RespostasAdmitidas Admitidas(string nome, bool cifrado) => new(
        DefinicoesDosNomes(cifrado),
        new HashSet<string>(StringComparer.Ordinal) { "NOME", "NOME_SOCIAL", "DESEJA_NOME_SOCIAL" },
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), new HashSet<Guid> { OfertaDoProcesso },
        new Dictionary<TermoNoFormulario, TermoAdmitido>(),
        FormulariosDoProcessoDeTeste.Produtores(DefinicoesDasRespostas.Keys.Concat(["NOME", "FAIXA_ETARIA", "MODALIDADE", "MODALIDADE_SEGUNDA_OPCAO"]), []))
    { NomeCivilDoLogin = nome, NomeSocialDoLogin = "Ariel Drumond" };
}
