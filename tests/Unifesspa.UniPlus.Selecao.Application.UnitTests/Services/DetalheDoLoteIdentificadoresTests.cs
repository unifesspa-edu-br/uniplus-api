namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DetalheDoLoteIdentificadoresTests
{
    private readonly ILoteDeNotasDoEnemRepository _lotes = Substitute.For<ILoteDeNotasDoEnemRepository>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MontarAsync_AcessoDecidido_RespeitaIdentificacao(bool permitido)
    {
        Guid inscricao = Guid.NewGuid();
        _lotes.ObterAusentesDoLoteAsync(default, default).ReturnsForAnyArgs(new Dictionary<Guid, IReadOnlyList<string>> { [inscricao] = ["LC"] });
        _lotes.ObterIdentificacoesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, IdentificacaoDoInscrito> { [inscricao] = new("Maria Teste Silva", "***.123.456-**") });
        LoteDeNotasDoEnemDto resultado = await Montador().MontarAsync(LoteComOcorrencias(inscricao), Consulta(permitido), CancellationToken.None);
        resultado.Ocorrencias!.Single(o => o.InscricaoId == inscricao).NomeDoCandidato.Should().Be(permitido ? "Maria Teste Silva" : null);
        resultado.Ocorrencias!.Single(o => o.InscricaoId == inscricao).CpfMascarado.Should().Be(permitido ? "***.123.456-**" : null);
        resultado.Ausentes!.Single().NomeDoCandidato.Should().Be(permitido ? "Maria Teste Silva" : null);
        resultado.Ausentes!.Single().CpfMascarado.Should().Be(permitido ? "***.123.456-**" : null);
        await _lotes.Received(permitido ? 1 : 0).ObterIdentificacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await _verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 1 && ids.Contains(inscricao)), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MontarAsync_ComPermissaoESemNome_MantemCpf()
    {
        Guid inscricao = Guid.NewGuid();
        _lotes.ObterAusentesDoLoteAsync(default, default).ReturnsForAnyArgs(new Dictionary<Guid, IReadOnlyList<string>> { [inscricao] = ["LC"] });
        _lotes.ObterIdentificacoesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, IdentificacaoDoInscrito> { [inscricao] = new(null, "***.123.456-**") });
        LoteDeNotasDoEnemDto resultado = await Montador().MontarAsync(Lote(), Consulta(verIdentificadores: true), CancellationToken.None);
        resultado.Ausentes!.Single().NomeDoCandidato.Should().BeNull();
        resultado.Ausentes!.Single().CpfMascarado.Should().Be("***.123.456-**");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void De_LinhaSemInscrito_RespeitaPermissao(bool permitido)
    {
        OcorrenciaDoLoteDeNotas ocorrencia = OcorrenciaDoLoteDeNotas.LinhaSemInscrito(Guid.NewGuid(), 1, "***.123.456-**", "Maria Teste Silva", "F");
        DetalheDoLoteDeNotas detalhe = new DetalheDoLoteDeNotas(new Dictionary<Guid, InscritoDoLote>(), new Dictionary<Guid, IReadOnlyList<string>>(),
            new Dictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>>(), new Dictionary<Guid, IdentificacaoDoInscrito>(), permitido);
        OcorrenciaDoLoteDto resultado = OcorrenciaDoLoteDto.De(ocorrencia, detalhe);
        resultado.NomeDoCandidato.Should().Be(permitido ? "Maria Teste Silva" : null);
        resultado.CpfMascarado.Should().Be(permitido ? "***.123.456-**" : null);
        resultado.Sexo.Should().Be("F");
    }

    private DetalheDoLoteDeNotasMontador Montador() => new(_lotes,
        new ContextoDaVersaoFixadaResolver(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<Unifesspa.UniPlus.Selecao.Application.Abstractions.IRegistroCodecsEnvelope>()),
        new AcessoAosIdentificadoresDoInscritoPeloInep(_verificador, new AcessoAsInscricoesExibidas(_verificador)));

    private static AcessoAosInscritosDoInep Consulta(bool verIdentificadores) =>
        new(new DecisaoPermitida(null!, null!, null!), verIdentificadores);

    private static LoteDeNotasDoEnem LoteComOcorrencias(Guid inscricao) => LoteDeNotasDoEnem.Registrar(
        new(Guid.NewGuid(), Guid.NewGuid(), "2025"), new("INEP_ENEM_RETORNO", "v1", new string('a', 64), new string('b', 64)),
        new("conta", null, DateTimeOffset.UnixEpoch), 3, Guid.NewGuid(),
        new ResultadoDoCruzamento([], [new(3, "***.123.456-**", "Maria Teste Silva", "F")],
            [new(inscricao, [new LinhaEmConflito(1, "000000000001", Areas()), new LinhaEmConflito(2, "000000000002", Areas())])]), new([], []));

    private static ResultadoDaAreaNoRetorno[] Areas() =>
        [.. AreaDoEnem.Todas.Select(area => new ResultadoDaAreaNoRetorno(area, 0, SituacaoDaProvaNoEnem.Ausente))];

    private static LoteDeNotasDoEnem Lote() => LoteDeNotasDoEnem.Registrar(
        new(Guid.NewGuid(), Guid.NewGuid(), "2025"), new("INEP_ENEM_RETORNO", "v1", new string('a', 64), new string('b', 64)),
        new("conta", null, DateTimeOffset.UnixEpoch), 0, Guid.NewGuid(), new ResultadoDoCruzamento([], [], []), new([], []));
}
