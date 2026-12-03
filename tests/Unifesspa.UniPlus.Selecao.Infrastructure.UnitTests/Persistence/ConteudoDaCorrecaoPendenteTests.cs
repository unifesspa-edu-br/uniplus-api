namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class ConteudoDaCorrecaoPendenteTests
{
    [Fact]
    public async Task CifrarELer_FormularioCompleto_RestauraEstadoEProtegeConteudo()
    {
        using ServiceProvider servicos = CriarServicos();
        ConteudoDaCorrecaoPendente conteudo = new(servicos.GetRequiredService<IUniPlusEncryptionService>());
        CorrecaoPendente original = CriarCorrecao();
        byte[] cifrado = await conteudo.CifrarAsync(original, CancellationToken.None);
        CorrecaoPendente restaurada = await RestaurarAsync(conteudo, original, cifrado);
        restaurada.Formulario.Preenchimento.Should().Be(original.Formulario.Preenchimento);
        restaurada.Formulario.FormulariosDasRespostas.Should().Be(original.Formulario.FormulariosDasRespostas);
        restaurada.Formulario.DefinicoesDasRespostas["NOME"].OpcoesPermitidas.Should().BeEquivalentTo("OPCAO");
        restaurada.ArquivosRetirados.Should().BeEquivalentTo(original.ArquivosRetirados);
        Encoding.UTF8.GetString(cifrado).Should().NotContain("Pessoa fictícia").And.NotContain("***.999.999-**");
    }

    private static Task<CorrecaoPendente> RestaurarAsync(ConteudoDaCorrecaoPendente conteudo, CorrecaoPendente original, byte[] cifrado) =>
        conteudo.LerAsync(new CorrecaoPendenteRecord
        {
            Id = original.Id,
            InscricaoId = original.InscricaoId,
            PreenchimentoId = original.PreenchimentoId,
            ConteudoCifrado = cifrado
        }, CancellationToken.None);

    [Fact]
    public async Task Cifrar_ConteudoDaCorrecao_MantemFormatoEChaveDosSensiveis()
    {
        using ServiceProvider servicos = CriarServicos();
        IUniPlusEncryptionService cifra = servicos.GetRequiredService<IUniPlusEncryptionService>();
        CorrecaoPendente correcao = CriarCorrecao();
        byte[] cifrado = await new ConteudoDaCorrecaoPendente(cifra).CifrarAsync(correcao, CancellationToken.None);
        byte[] plano = await cifra.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, cifrado, CancellationToken.None);
        using JsonDocument documento = JsonDocument.Parse(plano);
        JsonElement conteudo = documento.RootElement;
        conteudo.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("Formulario", "ArquivosRetirados");
        conteudo.GetProperty("Formulario").GetProperty("Preenchimento").GetProperty("Respostas").GetProperty("NOME").GetString().Should().Be("Pessoa fictícia");
        conteudo.GetProperty("ArquivosRetirados")[0].GetGuid().Should().Be(correcao.ArquivosRetirados.Single());
    }

    [Fact]
    public async Task CifrarELer_ComIndicacao_PreservaOferta()
    {
        using ServiceProvider servicos = CriarServicos();
        ConteudoDaCorrecaoPendente conteudo = new(servicos.GetRequiredService<IUniPlusEncryptionService>());
        Guid oferta = Guid.CreateVersion7();
        CorrecaoPendente original = ComIndicacao(oferta);

        CorrecaoPendente restaurada = await RestaurarAsync(conteudo, original, await conteudo.CifrarAsync(original, CancellationToken.None));

        restaurada.Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().Be(oferta);
    }

    [Fact]
    public async Task Ler_ConteudoAnteriorSemIndicacao_RestauraSemEscolha()
    {
        using ServiceProvider servicos = CriarServicos();
        IUniPlusEncryptionService cifra = servicos.GetRequiredService<IUniPlusEncryptionService>();
        ConteudoDaCorrecaoPendente conteudo = new(cifra);
        CorrecaoPendente original = CriarCorrecao();
        byte[] gravado = await conteudo.CifrarAsync(original, CancellationToken.None);
        byte[] plano = await cifra.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, gravado, CancellationToken.None);
        JsonNode documento = JsonNode.Parse(plano)!;
        documento["Formulario"]!["Preenchimento"]!.AsObject().Remove("ListaDeEspera").Should().BeTrue();
        byte[] antigo = await cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, JsonSerializer.SerializeToUtf8Bytes(documento), CancellationToken.None);

        (await RestaurarAsync(conteudo, original, antigo)).Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().BeNull();
    }

    private static CorrecaoPendente ComIndicacao(Guid oferta)
    {
        CorrecaoPendente modelo = CriarCorrecao();
        FormularioDaInscricao anterior = modelo.Formulario;
        PreenchimentoDoCandidato preenchimento = anterior.Preenchimento.ComOpcoes(OpcoesDeCursoDaInscricao.Reidratar(oferta, null, oferta));
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(anterior.VersaoFormularioId, preenchimento,
            anterior.Derivados, anterior.DefinicoesDasRespostas, anterior.FormulariosDasRespostas);
        return CorrecaoPendente.Criar(modelo.InscricaoId, modelo.PreenchimentoId, formulario);
    }

    private static ServiceProvider CriarServicos()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddUniPlusEncryption(configure: opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32]));
        return servicos.BuildServiceProvider();
    }

    private static CorrecaoPendente CriarCorrecao()
    {
        Dictionary<string, JsonElement> respostas = new()
        {
            ["NOME"] = JsonSerializer.SerializeToElement("Pessoa fictícia"),
            ["CPF"] = JsonSerializer.SerializeToElement("***.999.999-**")
        };
        FormularioDaInscricao formulario = CriarFormulario(respostas);
        CorrecaoPendente correcao = CorrecaoPendente.Criar(Guid.NewGuid(), Guid.NewGuid(), formulario);
        correcao.MarcarRetirada(Guid.NewGuid());
        return correcao;
    }
    private static FormularioDaInscricao CriarFormulario(Dictionary<string, JsonElement> respostas)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new()
        {
            ["FAMILIA"] = [new OcorrenciaDeGrupoInscricao("pessoa-1", respostas)]
        };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(Guid.NewGuid(), null), respostas, grupos,
            [new AceiteDeTermo("FORM", "TERMO", Guid.NewGuid(), "hash")]);
        return FormularioDaInscricao.Reidratar(Guid.NewGuid(), preenchimento, respostas,
            new Dictionary<string, DefinicaoDaResposta>
            {
                ["NOME"] = new(TipoDoValorDeResposta.Texto, false, false)
                { OpcoesPermitidas = new HashSet<string> { "OPCAO" } }
            },
            new FormulariosDasRespostas(new Dictionary<string, string> { ["NOME"] = "FORM" },
                new Dictionary<string, string> { ["FAMILIA"] = "FORM" }, new Dictionary<string, string> { ["FORM"] = "FASE" }));
    }

}
