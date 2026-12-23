namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComprovanteDaConvocacaoTests
{
    private static readonly Guid Inscricao = Guid.Parse("01a12693-0000-7000-8000-0000000000e1");
    private static readonly DateTimeOffset Instante = new(2026, 2, 3, 12, 0, 0, TimeSpan.Zero);

    private static readonly ConvocacaoDoComprovante Convocacao = new(
        Guid.Parse("01a12693-0000-7000-8000-0000000000c1"), "HABILITACAO",
        Guid.Parse("01a12693-0000-7000-8000-0000000000f1"), new("LB_EP", "Baixa renda e escola pública"), Vinculo: null);

    private static ConvocacaoDoComprovante ComVinculo() => Convocacao with { Vinculo = new(PossuiVinculo: true, Instante.AddHours(-1)) };

    private static PreenchimentoDoCandidato Preenchimento() => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(null, null),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["PROFISSAO"] = JsonSerializer.SerializeToElement("Pescadora") },
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal),
        [new AceiteDeTermo("HABILITACAO", "VERACIDADE", Guid.Parse("01a12693-0000-7000-8000-000000000001"), new string('a', 64))]);

    private static ComprovanteInscricao Emitir(ConvocacaoDoComprovante convocacao) => ComprovanteInscricao.EmitirDaConvocacao(
        Inscricao, "00000001", Instante, Preenchimento(), new Dictionary<string, JsonElement>(), [], convocacao);

    [Fact(DisplayName = "O comprovante da convocação grava a convocação, o formulário, a versão da chamada e a modalidade")]
    public void EmitirDaConvocacao_GravaAConvocacaoEConfereAIntegridade()
    {
        ComprovanteInscricao comprovante = Emitir(Convocacao);

        (comprovante.ConvocacaoId, comprovante.FormularioCodigo, comprovante.VersaoConfiguracaoId, comprovante.ModalidadeCodigo, comprovante.ModalidadeNome)
            .Should().Be(((Guid?)Convocacao.ConvocacaoId, Convocacao.FormularioCodigo, (Guid?)Convocacao.VersaoConfiguracaoId, "LB_EP", "Baixa renda e escola pública"));
        (comprovante.InscricaoId, comprovante.NumeroInscricao, comprovante.Instante).Should().Be((Inscricao, "00000001", Instante));
        comprovante.Modalidades.Should().BeNull();
        comprovante.ModalidadesSegundaOpcao.Should().BeNull();
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    [Fact(DisplayName = "O comprovante da convocação tem o hash golden")]
    public void EmitirDaConvocacao_TemOHashGolden() =>
        Emitir(Convocacao).HashIntegridade.Should().Be("907a145b8af8308eb75e1f9647dbeee95ca9fb8364151dbfadc62051600bb089");

    public static TheoryData<string, ConvocacaoDoComprovante> OutrasConvocacoes => new()
    {
        { "convocação", Convocacao with { ConvocacaoId = Guid.Parse("01a12693-0000-7000-8000-0000000000c2") } },
        { "formulário", Convocacao with { FormularioCodigo = "HETEROIDENTIFICACAO" } },
        { "versão da chamada", Convocacao with { VersaoConfiguracaoId = Guid.Parse("01a12693-0000-7000-8000-0000000000f2") } },
        { "código da modalidade", Convocacao with { Modalidade = new("LI_EP", "Baixa renda e escola pública") } },
        { "nome da modalidade", Convocacao with { Modalidade = new("LB_EP", "Escola pública") } },
    };

    [Theory(DisplayName = "Cada dado da convocação muda o hash")]
    [MemberData(nameof(OutrasConvocacoes))]
    public void Hash_ConvocacaoDiferente_HashDiferente(string campo, ConvocacaoDoComprovante outra) =>
        Emitir(outra).HashIntegridade.Should().NotBe(Emitir(Convocacao).HashIntegridade, $"o hash cobre {campo}");

    [Theory(DisplayName = "Alterar ou apagar uma coluna da convocação depois da emissão faz a integridade acusar")]
    [InlineData(nameof(ComprovanteInscricao.ConvocacaoId), "01a12693-0000-7000-8000-0000000000c2")]
    [InlineData(nameof(ComprovanteInscricao.ConvocacaoId), null)]
    [InlineData(nameof(ComprovanteInscricao.FormularioCodigo), "HETEROIDENTIFICACAO")]
    [InlineData(nameof(ComprovanteInscricao.VersaoConfiguracaoId), "01a12693-0000-7000-8000-0000000000f2")]
    [InlineData(nameof(ComprovanteInscricao.ModalidadeCodigo), "LI_EP")]
    [InlineData(nameof(ComprovanteInscricao.ModalidadeNome), "Escola pública")]
    public void IntegridadeConfere_ColunaDaConvocacaoAlterada_Acusa(string coluna, string? valor)
    {
        ComprovanteInscricao comprovante = Emitir(Convocacao);
        using ContextoDeAdulteracao contexto = new();
        Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry propriedade = contexto.Entry(comprovante).Property(coluna);

        propriedade.CurrentValue = valor is not null && Guid.TryParse(valor, out Guid id) ? id : valor;

        comprovante.IntegridadeConfere().Should().BeFalse();
    }

    [Fact(DisplayName = "O comprovante guarda a resposta sobre o vínculo que o envio usou")]
    public void EmitirDaConvocacao_ComResposta_GuardaOResultadoEOInstante()
    {
        ComprovanteInscricao comprovante = Emitir(ComVinculo());

        comprovante.Vinculo.Should().Be(new VinculoVerificado(true, Instante.AddHours(-1)));
        comprovante.IntegridadeConfere().Should().BeTrue();
        Emitir(Convocacao).Vinculo.Should().BeNull();
    }

    public static TheoryData<string, VinculoVerificado?> OutrasRespostas => new()
    {
        { "o resultado", new(false, Instante.AddHours(-1)) },
        { "o instante", new(true, Instante.AddHours(-2)) },
        { "a falta de resposta", null },
    };

    [Theory(DisplayName = "Outra resposta sobre o vínculo, ou nenhuma, muda o hash")]
    [MemberData(nameof(OutrasRespostas))]
    public void Hash_RespostaDiferente_HashDiferente(string caso, VinculoVerificado? outra) =>
        Emitir(Convocacao with { Vinculo = outra }).HashIntegridade.Should().NotBe(Emitir(ComVinculo()).HashIntegridade, $"o hash cobre {caso}");

    [Theory(DisplayName = "Trocar, apagar ou acrescentar a resposta sobre o vínculo depois da emissão faz a integridade acusar")]
    [InlineData(true, false)]
    [InlineData(true, null)]
    [InlineData(false, true)]
    public void IntegridadeConfere_RespostaAlterada_Acusa(bool emitidoComResposta, bool? gravadoDepois)
    {
        ComprovanteInscricao comprovante = Emitir(emitidoComResposta ? ComVinculo() : Convocacao);
        using ContextoDeAdulteracao contexto = new();
        contexto.Attach(comprovante);

        contexto.Entry(comprovante).Reference(static c => c.Vinculo).CurrentValue =
            gravadoDepois is { } possui ? new VinculoVerificado(possui, Instante.AddHours(-1)) : null;

        comprovante.IntegridadeConfere().Should().BeFalse();
    }

    [Fact(DisplayName = "O comprovante da inscrição não tem convocação")]
    public void Emitir_DaInscricao_SemColunasDeConvocacao()
    {
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, "00000001", Instante, Preenchimento(),
            new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(null, null));

        new object?[] { comprovante.ConvocacaoId, comprovante.FormularioCodigo, comprovante.VersaoConfiguracaoId, comprovante.ModalidadeCodigo, comprovante.ModalidadeNome }
            .Should().AllSatisfy(static coluna => coluna.Should().BeNull());
        comprovante.Vinculo.Should().BeNull();
        comprovante.HashIntegridade.Should().NotBe(Emitir(Convocacao).HashIntegridade);
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    [Fact(DisplayName = "Não se emite comprovante de convocação sem o formulário")]
    public void EmitirDaConvocacao_SemFormulario_Lanca()
    {
        Action emitir = () => Emitir(Convocacao with { FormularioCodigo = " " });

        emitir.Should().Throw<ArgumentException>();
    }
}
