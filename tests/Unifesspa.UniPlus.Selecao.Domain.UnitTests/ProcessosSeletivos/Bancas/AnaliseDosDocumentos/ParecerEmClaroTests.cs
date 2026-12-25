namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static ParecerDeTeste;

public sealed class ParecerEmClaroTests
{
    private static readonly Guid ComprovanteId = Guid.Parse("01990000-0000-7000-8000-000000000021");

    [Fact]
    public void De_ParecerConferido_DaUmIdentificadorProprioACadaRegistro()
    {
        ParecerEmClaro parecer = EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro)));

        parecer.Documentos.Select(static documento => documento.ItemId).Should().Equal(Primeiro.ItemId, Segundo.ItemId, Terceiro.ItemId);
        parecer.Documentos.Select(static documento => documento.Conteudo.ItemDoParecerId).Should().OnlyHaveUniqueItems();
        parecer.Marcacoes.RegistroId.Should().Be(parecer.Conteudo.ParecerId);
        parecer.Conteudo.Deferida.Should().BeFalse();
    }

    [Fact]
    public void De_DocumentoComDatas_LevaCadaDataAoRegistroDele() =>
        EmClaro(TudoAceito()).Documentos.Select(static documento => (documento.Conteudo.DataDeEmissao, documento.Conteudo.DataDeVencimento))
            .Should().Equal((null, null), (Emissao, Vencimento), (null, null));

    [Fact]
    public void TemOMesmoConteudoQue_OutroRegistroDoMesmoParecer_EOMesmo() =>
        EmClaro(TudoAceito()).TemOMesmoConteudoQue(EmClaro(TudoAceito())).Should().BeTrue();

    [Fact]
    public void TemOMesmoConteudoQue_ItensDoEditalEmOutraOrdem_EOMesmo()
    {
        ParecerEmClaro primeiro = EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { ItensDoEdital = ["9.14", "10.2"] }));
        ParecerEmClaro segundo = EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { ItensDoEdital = ["10.2", "9.14"] }));

        primeiro.TemOMesmoConteudoQue(segundo).Should().BeTrue();
    }

    [Fact]
    public void TemOMesmoConteudoQue_CadaAlteracao_EOutroConteudo()
    {
        ParecerEmClaro vigente = EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro)));
        ParecerEmClaro[] alterados =
        [
            EmClaro(TudoAceito()),
            EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { Texto = "Outro texto." })),
            EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { ItensDoEdital = ["9.14"] })),
            EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro)) with { Marcacoes = [new(ArquivoLegivel, "NAO_ATENDIDO"), new(DocumentoAssinado, "ATENDIDO")] }),
            EmClaro(ComSegundo(Aceito(Segundo) with { DataDeEmissao = Emissao.AddDays(-1) })),
            EmClaro(ComSegundo(Aceito(Segundo) with { DataDeVencimento = Vencimento.AddDays(1) })),
            EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro)), Guid.CreateVersion7()),
            EmClaro(ComPrimeiroNaoAceito(NaoAceito(Primeiro)), arquivo: new string('b', 64)),
        ];

        alterados.Should().AllSatisfy(alterado => vigente.TemOMesmoConteudoQue(alterado).Should().BeFalse());
    }

    [Fact(DisplayName = "Responder igual sobre outra escolha da lista de conferência não repete o parecer")]
    public void TemOMesmoConteudoQue_OutraEscolhaDaLista_EOutroConteudo()
    {
        ParecerEmClaro vigente = EmClaro(TudoAceito(), escolha: Guid.CreateVersion7());

        vigente.TemOMesmoConteudoQue(EmClaro(TudoAceito(), escolha: Guid.CreateVersion7())).Should().BeFalse();
    }

    private static ParecerInformado ComSegundo(DecisaoInformada decisao) =>
        ComPrimeiroNaoAceito(NaoAceito(Primeiro)) with { Itens = [NaoAceito(Primeiro), decisao, Aceito(Terceiro)] };

    private static ParecerEmClaro EmClaro(
        ParecerInformado parecer, Guid? comprovanteId = null, string? arquivo = null, Guid? escolha = null) => ParecerEmClaro.De(
            Conferir(parecer).Value!,
            [.. Analise.ADecidir.Select(item => new ArquivosDoItem(item.ItemId, comprovanteId ?? ComprovanteId, [arquivo ?? new string('a', 64)]))],
            escolha);
}
