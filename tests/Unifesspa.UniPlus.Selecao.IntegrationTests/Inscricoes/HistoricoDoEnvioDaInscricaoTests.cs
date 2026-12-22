namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDoHistoricoDoEnvio;

/// <summary>O envio grava no histórico o que mudou nas respostas, nos endereços e nos aceites, e só isso (ADR-0141).</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class HistoricoDoEnvioDaInscricaoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDoHistoricoDoEnvio _cenario = new(fixture);

    [Fact(DisplayName = "O primeiro envio registra como gravado cada resposta, endereço e aceite, com a conta e o instante do envio")]
    public async Task PrimeiroEnvio_RegistraCadaValorEnviado()
    {
        Inscricao inscricao = await _cenario.EnviarAsync(await _cenario.PrepararAsync(nameof(PrimeiroEnvio_RegistraCadaValorEnviado)));

        List<HistoricoDaResposta> historico = await _cenario.HistoricoAsync();
        historico.Should().AllSatisfy(h =>
        {
            h.Operacao.Should().Be(OperacaoDoHistoricoDaResposta.Gravado);
            h.Autoria.Should().Be(AutoriaDoHistorico.PessoaCandidata);
            h.Conta.Should().Be("conta-fernanda-drumond");
            h.RegistradoEm.Should().Be(_cenario.UltimoEnvio);
            h.RecursoId.Should().BeNull();
        });
        await ConferirUmRegistroPorLinhaAsync(inscricao.Id, historico);
        historico.Where(static h => h.DadoCodigo == Edicoes).OrderBy(static h => h.Posicao).Select(static h => (h.Posicao, h.ValorJson)).Should().Equal((0, "\"2024\""), (1, "\"2025\""));
        historico.Single(static h => h.DadoCodigo == "NATURALIDADE_MUNICIPIO").ValorJson.Should().Contain("1504208").And.Contain("Marabá");
    }

    private async Task ConferirUmRegistroPorLinhaAsync(Guid inscricaoId, List<HistoricoDaResposta> historico)
    {
        await using UniPlusDbContext db = _cenario.Cenario.CriarDbContext();
        int respostas = await db.RespostasDaInscricao.CountAsync(r => r.InscricaoId == inscricaoId);
        historico.Count(static h => h.Tipo is not (TipoDoValorDeResposta.Endereco or TipoDoValorDeResposta.Aceite)).Should().Be(respostas);
        historico.Count(static h => h.Tipo == TipoDoValorDeResposta.Endereco).Should().Be(1);
        historico.Where(static h => h.Tipo == TipoDoValorDeResposta.Aceite).Select(static h => h.DadoCodigo).Should().BeEquivalentTo("DECLARACAO_VERACIDADE", TermoFacultativo);
        historico.Select(static h => h.Origem).Should().Contain(OrigemDaResposta.Calculada, "a UF e o município de residência são calculados no envio");
    }

    [Fact(DisplayName = "Reenviar sem mudar nada não registra nenhuma linha")]
    public async Task Reenvio_SemMudanca_NaoRegistraNada()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(Reenvio_SemMudanca_NaoRegistraNada));
        await _cenario.EnviarAsync(pedido);
        int registros = (await _cenario.HistoricoAsync()).Count;

        await _cenario.EnviarAsync(pedido);
        await _cenario.EnviarAsync(pedido with { Aceites = [.. pedido.Aceites!.Reverse()] });

        (await _cenario.HistoricoAsync()).Should().HaveCount(registros);
    }

    public static TheoryData<string, object, TipoDoValorDeResposta, string> RespostasAlteradas => new()
    {
        { "NOME_MAE", "Joana Drumond", TipoDoValorDeResposta.Texto, "\"Joana Drumond\"" },
        { "RG_DATA_EMISSAO", "2011-02-03", TipoDoValorDeResposta.Data, "\"2011-02-03\"" },
        { "NATURALIDADE_MUNICIPIO", "1501402", TipoDoValorDeResposta.Municipio, "1501402" },
        { "ENDERECO_RESIDENCIAL", Endereco("Rua Nova"), TipoDoValorDeResposta.Endereco, "Rua Nova" },
    };

    [Theory(DisplayName = "Mudar uma resposta no reenvio registra só ela, com o valor novo")]
    [MemberData(nameof(RespostasAlteradas))]
    public async Task Reenvio_UmaRespostaAlterada_RegistraSoEla(string dado, object valor, TipoDoValorDeResposta tipo, string trecho)
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync($"{nameof(Reenvio_UmaRespostaAlterada_RegistraSoEla)}-{dado}");
        await _cenario.EnviarAsync(pedido);

        await _cenario.EnviarAsync(Com(pedido, (dado, valor)));

        HistoricoDaResposta registro = (await _cenario.HistoricoDoUltimoEnvioAsync()).Should().ContainSingle().Subject;
        (registro.DadoCodigo, registro.Operacao, registro.Tipo).Should().Be((dado, OperacaoDoHistoricoDaResposta.Gravado, tipo));
        registro.ValorJson.Should().Contain(trecho);
    }

    [Fact(DisplayName = "Numa lista, o valor trocado é gravado na posição dele e a posição que sobrou é removida")]
    public async Task Reenvio_ListaMenor_RegistraATrocaEARemocao()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(Reenvio_ListaMenor_RegistraATrocaEARemocao));
        await _cenario.EnviarAsync(pedido);

        await _cenario.EnviarAsync(Com(pedido, (Edicoes, new[] { "2027" })));

        (await _cenario.HistoricoDoUltimoEnvioAsync()).Select(static h => (h.DadoCodigo, h.Posicao, h.Operacao, h.ValorJson)).Should().BeEquivalentTo(
        [
            (Edicoes, (int?)0, OperacaoDoHistoricoDaResposta.Gravado, "\"2027\""),
            (Edicoes, (int?)1, OperacaoDoHistoricoDaResposta.Removido, (string?)null),
        ]);
    }

    [Fact(DisplayName = "Deixar de aceitar um termo registra a remoção, e aceitá-lo de novo registra a versão aceita")]
    public async Task Reenvio_AceiteRetiradoEDevolvido_RegistraRemocaoEGravacao()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(Reenvio_AceiteRetiradoEDevolvido_RegistraRemocaoEGravacao));
        await _cenario.EnviarAsync(pedido);

        await _cenario.EnviarAsync(pedido with { Aceites = [pedido.Aceites![0]] });
        HistoricoDaResposta remocao = (await _cenario.HistoricoDoUltimoEnvioAsync()).Should().ContainSingle().Subject;
        await _cenario.EnviarAsync(pedido);
        HistoricoDaResposta gravacao = (await _cenario.HistoricoDoUltimoEnvioAsync()).Should().ContainSingle().Subject;

        (remocao.DadoCodigo, remocao.Tipo, remocao.Operacao).Should().Be((TermoFacultativo, TipoDoValorDeResposta.Aceite, OperacaoDoHistoricoDaResposta.Removido));
        (gravacao.DadoCodigo, gravacao.Operacao).Should().Be((TermoFacultativo, OperacaoDoHistoricoDaResposta.Gravado));
        using JsonDocument aceite = JsonDocument.Parse(gravacao.ValorJson!);
        aceite.RootElement.GetProperty("versaoId").GetGuid().Should().Be(pedido.Aceites[1].VersaoId!.Value);
        aceite.RootElement.GetProperty("hashVersao").GetString().Should().Be(pedido.Aceites[1].HashVersao);
    }

    [Theory(DisplayName = "O número de documento e o dado de cifra individual entram só cifrados, com os bytes da resposta gravada, e não vão ao log do banco")]
    [InlineData("RG_NUMERO", "998877665", SelecaoEncryptionKeys.IdentificadoresAesGcm)]
    [InlineData("IDENTIDADE_GENERO", "PESSOA_CIS", SelecaoEncryptionKeys.SensiveisAesGcm)]
    public async Task Reenvio_ValorCifradoAlterado_RegistraSoACifra(string dado, string valor, string chave)
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync($"{nameof(Reenvio_ValorCifradoAlterado_RegistraSoACifra)}-{dado}");
        Inscricao inscricao = await _cenario.EnviarAsync(pedido);
        List<string> log = [];
        await using (UniPlusDbContext db = ContextoComLog(log))
        {
            (await _cenario.TentarEnviarAsync(db, Com(pedido, (dado, valor)))).IsSuccess.Should().BeTrue();
        }

        HistoricoDaResposta registro = (await _cenario.HistoricoDoUltimoEnvioAsync()).Should().ContainSingle().Subject;
        registro.DadoCodigo.Should().Be(dado);
        registro.ValorJson.Should().BeNull();
        JsonSerializer.Deserialize<string>(await fixture.Encryption.DecryptAsync(chave, registro.ValorCifrado!)).Should().Be(valor);
        registro.ValorCifrado.Should().Equal(await CifraGravadaAsync(inscricao.Id, dado));
        log.Should().Contain(static m => m.Contains("historicos_das_respostas", StringComparison.Ordinal)).And.NotContain(m => m.Contains(valor, StringComparison.Ordinal));
    }

    private async Task<byte[]> CifraGravadaAsync(Guid inscricaoId, string dado)
    {
        await using UniPlusDbContext db = _cenario.Cenario.CriarDbContext();
        RespostaDaInscricaoRecord linha = await db.RespostasDaInscricao.SingleAsync(r => r.InscricaoId == inscricaoId && r.DadoCodigo == dado);
        return linha.ValorCifrado!;
    }

    private MonolitoDbContext ContextoComLog(List<string> log) => new(new DbContextOptionsBuilder<MonolitoDbContext>(
            UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
        .UseNpgsql(fixture.ConnectionString).LogTo(log.Add, LogLevel.Debug).Options);

    [Fact(DisplayName = "Mudar a resposta de uma pessoa da família registra só essa resposta, com o identificador que a pessoa já tinha")]
    public async Task Reenvio_PessoaMantida_RegistraSoARespostaAlterada()
    {
        InscricaoRequest pedido = ComFamilia(await _cenario.PrepararAsync(nameof(Reenvio_PessoaMantida_RegistraSoARespostaAlterada)),
            ("membro-1", "7654321", "Mãe"), ("membro-2", "1112223", "Pai"));
        Inscricao inscricao = await _cenario.EnviarAsync(pedido);
        Guid pessoa = await PessoaAsync(inscricao.Id, "membro-2");

        await _cenario.EnviarAsync(ComFamilia(pedido, ("membro-2", "1112223", "Padrasto"), ("membro-1", "7654321", "Mãe")));

        HistoricoDaResposta registro = (await _cenario.HistoricoDoUltimoEnvioAsync()).Should().ContainSingle().Subject;
        registro.Should().BeEquivalentTo(new { OcorrenciaId = pessoa, GrupoCodigo = Familia, MembroId = "membro-2", DadoCodigo = "PARENTESCO_MEMBRO_FAMILIA", ValorJson = "\"Padrasto\"" });
        (await PessoaAsync(inscricao.Id, "membro-2")).Should().Be(pessoa);
    }

    [Fact(DisplayName = "Trocar uma pessoa da família por outra registra a remoção das respostas dela e a gravação das respostas da nova")]
    public async Task Reenvio_PessoaTrocada_RegistraRemocaoEGravacao()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(Reenvio_PessoaTrocada_RegistraRemocaoEGravacao));
        Inscricao inscricao = await _cenario.EnviarAsync(pedido);
        Guid retirada = await PessoaAsync(inscricao.Id, "membro-1");

        await _cenario.EnviarAsync(ComFamilia(pedido, ("membro-9", "5556667", "Pai")));

        ConferirTroca(await _cenario.HistoricoDoUltimoEnvioAsync(), retirada, await PessoaAsync(inscricao.Id, "membro-9"));
    }

    private static void ConferirTroca(List<HistoricoDaResposta> historico, Guid retirada, Guid incluida)
    {
        historico.Select(static h => (h.MembroId, h.OcorrenciaId, h.DadoCodigo, h.Operacao)).Should().BeEquivalentTo(
        [
            ("membro-1", (Guid?)retirada, "RG_NUMERO_MEMBRO", OperacaoDoHistoricoDaResposta.Removido),
            ("membro-1", (Guid?)retirada, "PARENTESCO_MEMBRO_FAMILIA", OperacaoDoHistoricoDaResposta.Removido),
            ("membro-9", (Guid?)incluida, "RG_NUMERO_MEMBRO", OperacaoDoHistoricoDaResposta.Gravado),
            ("membro-9", (Guid?)incluida, "PARENTESCO_MEMBRO_FAMILIA", OperacaoDoHistoricoDaResposta.Gravado),
        ]);
        historico.Where(static h => h.MembroId == "membro-1").Should().AllSatisfy(static h => (h.ValorJson is null && h.ValorCifrado is null).Should().BeTrue());
    }

    private async Task<Guid> PessoaAsync(Guid inscricaoId, string membro)
    {
        await using UniPlusDbContext db = _cenario.Cenario.CriarDbContext();
        return (await db.OcorrenciasDeGrupoDaInscricao.SingleAsync(o => o.InscricaoId == inscricaoId && o.MembroId == membro)).Id;
    }
}
