namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RespostasDaInscricaoSemRecursoTests
{
    [Fact]
    public async Task LerCpf_RespostaDoRecurso_DevolveSomenteADaInscricao()
    {
        Guid inscricao = Guid.NewGuid();
        List<RespostaDaInscricaoRecord> respostas = Respostas(inscricao, ConjuntoBasicoDaInscricao.Cpf);
        respostas[0].ValorCifrado = [1];
        respostas[1].ValorCifrado = null;
        Dictionary<Guid, string> resultado = await CpfDaInscricao.LerAsync(new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>(respostas),
            new ValorGravadoDaResposta(new CifraDeTeste(JsonSerializer.Serialize(PersonasDeTeste.KevinCarvalho.Valor)), new RespostasCifradasLidas()), CancellationToken.None);
        resultado.Should().ContainSingle().Which.Value.Should().Be(PersonasDeTeste.KevinCarvalho.Valor);
    }

    [Fact]
    public async Task LerNome_RespostaDoRecurso_DevolveSomenteADaInscricao()
    {
        Guid inscricao = Guid.NewGuid();
        List<RespostaDaInscricaoRecord> respostas = Respostas(inscricao, ConjuntoBasicoDaInscricao.Nome);
        respostas[0].Tipo = TipoDoValorDeResposta.Texto;
        respostas[0].ValorTexto = "Fernanda";
        respostas[1].ValorTexto = "Outro nome";
        Dictionary<Guid, string> resultado = await new NomeDeExibicaoDaInscricao(new ValorGravadoDaResposta(new CifraDeTeste(""), new RespostasCifradasLidas())).LerAsync(new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>(respostas), [inscricao], CancellationToken.None);
        resultado.Should().ContainSingle().Which.Value.Should().Be("Fernanda");
    }

    [Fact]
    public void EdicoesEscolhidas_RespostaDoRecurso_DevolveSomenteADaInscricao()
    {
        List<RespostaDaInscricaoRecord> respostas = Respostas(Guid.NewGuid(), EdicaoDoEnem.Dado);
        InscritosDaEdicaoDoEnem.EdicoesEscolhidas(respostas.AsQueryable()).Should().ContainSingle().Which.Should().BeSameAs(respostas[0]);
    }

    [Fact]
    public void RespostasIdentificadoras_RespostaDoRecurso_DevolveSomenteADaInscricao()
    {
        Guid inscricao = Guid.NewGuid();
        List<RespostaDaInscricaoRecord> respostas = Respostas(inscricao, "DOCUMENTO");
        respostas.ForEach(r => r.ValorCifrado = [1]);
        InscricaoRepository.RespostasIdentificadoras(respostas.AsQueryable(), inscricao, "DOCUMENTO", null)
            .Should().ContainSingle().Which.Should().BeSameAs(respostas[0]);
    }

    private static List<RespostaDaInscricaoRecord> Respostas(Guid inscricao, string dado) =>
    [
        new() { InscricaoId = inscricao, DadoCodigo = dado, Origem = OrigemDaResposta.Informada },
        new() { InscricaoId = inscricao, DadoCodigo = dado, Origem = OrigemDaResposta.Informada, RecursoId = Guid.NewGuid() },
    ];
}
