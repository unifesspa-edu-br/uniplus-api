namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A tradução dos aceites conserva o formulário de cada termo.
/// </summary>
public sealed class AceitesDaInscricaoPorFormularioTests
{
    private static readonly AceiteDeTermo[] AceitesDoTeste =
    [
        new("INSCRICAO", "CIENCIA_DO_EDITAL", new Guid("11111111-1111-4111-8111-111111111111"), "hash-da-inscricao"),
        new("HABILITACAO", "CIENCIA_DO_EDITAL", new Guid("22222222-2222-4222-8222-222222222222"), "hash-da-habilitacao"),
    ];

    private readonly TraducaoDaInscricao _traducao = new(new ValorGravadoDaResposta(new CifraQueNaoSeUsa(), new RespostasCifradasLidas()));

    [Fact]
    public async Task LinhasAsync_DoisFormularios_GravaOrdemEmCadaPreenchimento()
    {
        Inscricao inscricao = InscricaoComAceites(AceitesDoTeste);
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], DateTimeOffset.UnixEpoch);
        LinhasDaInscricao linhas = await _traducao.LinhasAsync(ConteudoParaGravar.Da(inscricao), preenchimentos, CancellationToken.None);
        linhas.Aceites.Should().HaveCount(2);
        linhas.Aceites.Select(a => (a.Ordem, preenchimentos.Single(p => p.Id == a.PreenchimentoId).FormularioCodigo))
            .Should().Equal((0, "INSCRICAO"), (0, "HABILITACAO"));
    }

    [Fact]
    public async Task LinhasAsync_VariosTermosEmCadaFormulario_NumeraCadaFormularioSeparadamente()
    {
        AceiteDeTermo[] aceites = [AceitesDoTeste[0], AceitesDoTeste[1], AceitesDoTeste[0] with { Codigo = "OUTRO" }];
        Inscricao inscricao = InscricaoComAceites(aceites);
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], DateTimeOffset.UnixEpoch);
        LinhasDaInscricao linhas = await _traducao.LinhasAsync(ConteudoParaGravar.Da(inscricao), preenchimentos, CancellationToken.None);
        linhas.Aceites.Select(a => (a.Ordem, preenchimentos.Single(p => p.Id == a.PreenchimentoId).FormularioCodigo))
            .Should().Equal((0, "INSCRICAO"), (1, "INSCRICAO"), (0, "HABILITACAO"));
    }

    [Fact]
    public async Task LinhasAsync_FormularioSemPreenchimento_RecusaAceite()
    {
        Inscricao inscricao = InscricaoComAceites(AceitesDoTeste);
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], DateTimeOffset.UnixEpoch);
        preenchimentos.RemoveAll(p => p.FormularioCodigo == "HABILITACAO");
        Func<Task> gravar = () => _traducao.LinhasAsync(ConteudoParaGravar.Da(inscricao), preenchimentos, CancellationToken.None);
        await gravar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "A inscrição lida devolve cada aceite com o formulário gravado, na ordem gravada")]
    public async Task InscricaoAsync_LinhasDeAceite_DevolvemOFormularioDeCadaAceite()
    {
        Inscricao gravada = InscricaoComAceites(AceitesDoTeste);
        LinhasDaInscricao linhas = await _traducao.LinhasAsync(ConteudoParaGravar.Da(gravada), PreenchimentosDaInscricao.Preparar(gravada, [], DateTimeOffset.UnixEpoch), CancellationToken.None);
        linhas.Aceites.Reverse();
        InscricaoRecord registro = new() { Id = gravada.Id, CreatedAt = DateTimeOffset.UnixEpoch };
        TraducaoDaInscricao.PreencherRegistro(registro, gravada, new byte[32]);

        Inscricao lida = await _traducao.InscricaoAsync(registro, linhas, CancellationToken.None);

        lida.Formulario.Preenchimento.Aceites.Should().Equal(AceitesDoTeste.Reverse());
    }

    private static Inscricao InscricaoComAceites(IReadOnlyList<AceiteDeTermo> aceites)
    {
        Cpf cpf = PersonasDeTeste.KevinCarvalho;
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(
            Guid.CreateVersion7(), PreenchimentoComCpf(cpf, aceites), new Dictionary<string, JsonElement>(StringComparer.Ordinal), DefinicaoDoCpf(), new FormulariosDasRespostas(
                [KeyValuePair.Create(ConjuntoBasicoDaInscricao.Cpf, "INSCRICAO")], [], [KeyValuePair.Create("INSCRICAO", "INSCRICAO"), KeyValuePair.Create("HABILITACAO", "HABILITACAO")]));

        return Inscricao.Reidratar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TitularDaInscricao.Reidratar(cpf, "conta-ficticia", "emissor-ficticio"),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Rascunho, null, null),
            formulario,
            1,
            new DatasDeGravacaoDaInscricao(DateTimeOffset.UnixEpoch, null));
    }

    private static PreenchimentoDoCandidato PreenchimentoComCpf(Cpf cpf, IReadOnlyList<AceiteDeTermo> aceites) =>
        PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [ConjuntoBasicoDaInscricao.Cpf] = JsonSerializer.SerializeToElement(cpf.Valor) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal),
            aceites);

    private static Dictionary<string, DefinicaoDaResposta> DefinicaoDoCpf() => new(StringComparer.Ordinal)
    {
        [ConjuntoBasicoDaInscricao.Cpf] = new DefinicaoDaResposta(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false),
    };

    private sealed class CifraQueNaoSeUsa : IUniPlusEncryptionService
    {
        public Task<byte[]> EncryptAsync(string keyName, byte[] plaintext, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A inscrição do teste não tem resposta cifrada.");

        public Task<byte[]> DecryptAsync(string keyName, byte[] ciphertext, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("A inscrição do teste não tem resposta cifrada.");
    }
}
