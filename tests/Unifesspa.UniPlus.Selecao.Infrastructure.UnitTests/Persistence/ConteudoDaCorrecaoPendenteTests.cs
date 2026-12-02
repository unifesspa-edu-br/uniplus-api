namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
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
        CorrecaoPendente restaurada = await conteudo.LerAsync(new CorrecaoPendenteRecord
        {
            Id = original.Id,
            InscricaoId = original.InscricaoId,
            PreenchimentoId = original.PreenchimentoId,
            ConteudoCifrado = cifrado
        }, CancellationToken.None);
        restaurada.Formulario.Preenchimento.Should().Be(original.Formulario.Preenchimento);
        restaurada.Formulario.FormulariosDasRespostas.Should().Be(original.Formulario.FormulariosDasRespostas);
        restaurada.Formulario.DefinicoesDasRespostas["NOME"].OpcoesPermitidas.Should().BeEquivalentTo("OPCAO");
        restaurada.ArquivosRetirados.Should().BeEquivalentTo(original.ArquivosRetirados);
        Encoding.UTF8.GetString(cifrado).Should().NotContain("Pessoa fictícia").And.NotContain("***.999.999-**");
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
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new()
        {
            ["FAMILIA"] =
            [new OcorrenciaDeGrupoInscricao("pessoa-1", respostas)]
        };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(Guid.NewGuid(), null), respostas, grupos,
            [new AceiteDeTermo("FORM", "TERMO", Guid.NewGuid(), "hash")]);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(Guid.NewGuid(), preenchimento, respostas,
            new Dictionary<string, DefinicaoDaResposta>
            {
                ["NOME"] = new(TipoDoValorDeResposta.Texto, false, false)
                { OpcoesPermitidas = new HashSet<string> { "OPCAO" } }
            },
            new FormulariosDasRespostas(new Dictionary<string, string> { ["NOME"] = "FORM" },
                new Dictionary<string, string> { ["FAMILIA"] = "FORM" }, new Dictionary<string, string> { ["FORM"] = "FASE" }));
        CorrecaoPendente correcao = CorrecaoPendente.Criar(Guid.NewGuid(), Guid.NewGuid(), formulario);
        correcao.MarcarRetirada(Guid.NewGuid());
        return correcao;
    }
}
