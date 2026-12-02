namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class NumeroDaCinNaInscricaoTests
{
    private readonly CenarioDeInscricaoPublicada _cenario;

    public NumeroDaCinNaInscricaoTests(InscricaoDbFixture fixture) => _cenario = new CenarioDeInscricaoPublicada(fixture);

    [Fact]
    public async Task Salvar_CinComOutroNumero_CifraECopiaCpfParaDono()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Salvar_CinComOutroNumero_CifraECopiaCpfParaDono));
        (Guid processoId, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        Result<InscricaoDto> salvo = await _cenario.SalvarAsync(db, processoId, Pedido(processo, "CIN"), inicio.ETag);
        salvo.IsSuccess.Should().BeTrue(salvo.Error?.Message);
        await ConferirCifraAsync(inicio.Id);
        await ConferirLeituraAsync(processoId);
    }

    [Theory]
    [InlineData("CIN")]
    [InlineData("RG")]
    public async Task Enviar_ComDocumento_CopiaOuDescartaNumero(string documento)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Enviar_ComDocumento_CopiaOuDescartaNumero) + documento);
        (Guid processoId, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        (await _cenario.RelerAsync(processoId)).Inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("CIN_NUMERO");
        Result<ReciboDaInscricaoDto> enviado = await _cenario.EnviarAsync(db, processoId, Pedido(processo, documento), inicio.ETag, "00000907");
        enviado.IsSuccess.Should().BeTrue(enviado.Error?.Message ?? string.Join("; ", enviado.Errors.Select(static e => e.Error.Code)));
        (Inscricao inscricao, _) = await _cenario.RelerAsync(processoId);
        ConferirNumero(inscricao, documento);
        string documentoNoReenvio = documento == "CIN" ? "RG" : "CIN";
        Result<ReciboDaInscricaoDto> reenviado = await _cenario.EnviarAsync(db, processoId, Pedido(processo, documentoNoReenvio), inscricao.ETag, "00000907");
        reenviado.IsSuccess.Should().BeTrue(reenviado.Error?.Message);
        ConferirNumero((await _cenario.RelerAsync(processoId)).Inscricao, documentoNoReenvio);
    }

    private static void ConferirNumero(Inscricao inscricao, string documento)
    {
        IReadOnlyDictionary<string, JsonElement> respostas = inscricao.Formulario.Preenchimento.Respostas;
        if (documento == "CIN")
        {
            respostas["CIN_NUMERO"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        }
        else
        {
            respostas.Should().NotContainKey("CIN_NUMERO");
        }
    }

    private async Task ConferirCifraAsync(Guid id)
    {
        await using NpgsqlConnection conexao = new(_cenario.StringDeConexao);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = conexao.CreateCommand();
        comando.CommandText = "SELECT valor_texto, valor_cifrado FROM selecao.respostas_da_inscricao WHERE inscricao_id = @id AND codigo_do_dado = 'CIN_NUMERO'";
        comando.Parameters.AddWithValue("id", id);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        leitor["valor_texto"].Should().Be(DBNull.Value);
        Encoding.UTF8.GetString((byte[])leitor["valor_cifrado"]).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
    }

    private async Task ConferirLeituraAsync(Guid processoId)
    {
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        Result<InscricaoDto> dono = await _cenario.ObterAsync(leitura, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        dono.IsSuccess.Should().BeTrue(dono.Error?.Message);
        dono.Value!.Formulario.Respostas["CIN_NUMERO"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        Result<InscricaoDto> outro = await _cenario.ObterAsync(leitura, processoId, UsuarioComCpf(PersonasDeTeste.KevinCarvalho));
        outro.IsFailure.Should().BeTrue();
    }

    private static InscricaoRequest Pedido(ProcessoSeletivo processo, string documento) => PedidoDeEnvio(processo, new Dictionary<string, JsonElement>
    {
        ["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement(documento),
        [$"{documento}_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("SSP"),
        ["CIN_NUMERO"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor),
        ["RG_NUMERO"] = JsonSerializer.SerializeToElement("1234567"),
        ["RG_UF"] = JsonSerializer.SerializeToElement("PA"),
        ["RG_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01"),
        ["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("SSP"),
        ["DOCUMENTO_IDENTIFICACAO_UF"] = JsonSerializer.SerializeToElement("PA"),
        ["DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01"),
        ["CIN_VALIDADE_INDETERMINADA"] = JsonSerializer.SerializeToElement(true),
    });
}
