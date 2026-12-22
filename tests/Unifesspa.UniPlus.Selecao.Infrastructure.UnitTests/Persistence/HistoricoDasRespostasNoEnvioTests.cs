namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>O que o envio põe no histórico a partir dos valores enviados antes e depois dele.</summary>
public sealed class HistoricoDasRespostasNoEnvioTests
{
    private static readonly AutoriaDoEnvio Autoria = new(Guid.NewGuid(), "conta-1", new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

    private readonly PreenchimentoDoFormularioRecord _enviado = Preenchimento(SituacaoDoPreenchimento.Enviado);

    [Fact(DisplayName = "No primeiro envio, cada valor entra como gravado, com a autoria, o instante e a fase do preenchimento")]
    public async Task Registrar_SemNadaAntes_GravaCadaValor()
    {
        LinhasDaInscricao depois = Linhas(Texto("NOME_MAE", "Maria"));

        HistoricoDaResposta registro = (await RegistrarAsync(Linhas(), depois)).Should().ContainSingle().Subject;

        (registro.InscricaoId, registro.PreenchimentoId, registro.FaseChave).Should().Be((Autoria.InscricaoId, _enviado.Id, "INSCRICAO"));
        (registro.Autoria, registro.Conta, registro.RegistradoEm).Should().Be((AutoriaDoHistorico.PessoaCandidata, Autoria.Conta, Autoria.Instante));
        (registro.DadoCodigo, registro.Operacao, registro.Tipo, registro.ValorJson).Should().Be(
            ("NOME_MAE", OperacaoDoHistoricoDaResposta.Gravado, TipoDoValorDeResposta.Texto, "\"Maria\""));
        registro.Invoking(static r => r.Conferir()).Should().NotThrow();
    }

    [Fact(DisplayName = "O mesmo valor cifrado de novo, com outros bytes, não é mudança")]
    public async Task Registrar_MesmoValorComOutraCifra_NaoGrava()
    {
        (await RegistrarAsync(Linhas(Cifrada("RG_NUMERO", 1, "111")), Linhas(Cifrada("RG_NUMERO", 2, "111")))).Should().BeEmpty();
    }

    [Fact(DisplayName = "O valor cifrado que mudou entra com os bytes da linha nova e sem valor em claro")]
    public async Task Registrar_ValorCifradoAlterado_GravaSoOsBytesNovos()
    {
        RespostaDaInscricaoRecord nova = Cifrada("RG_NUMERO", 2, "222");

        HistoricoDaResposta registro = (await RegistrarAsync(Linhas(Cifrada("RG_NUMERO", 1, "111")), Linhas(nova))).Should().ContainSingle().Subject;

        registro.ValorCifrado.Should().Equal(nova.ValorCifrado!);
        registro.ValorJson.Should().BeNull();
    }

    [Fact(DisplayName = "O valor retirado entra como removido, sem valor e com a pessoa e o preenchimento em que estava")]
    public async Task Registrar_ValorDaPessoaRetirado_GravaRemocaoSemValor()
    {
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = Pessoa("membro-1");
        LinhasDaInscricao antes = Linhas(DaPessoa(pessoa, Texto("PARENTESCO", "Mãe")));
        antes.Ocorrencias.Add(pessoa);

        HistoricoDaResposta registro = (await RegistrarAsync(antes, Linhas())).Should().ContainSingle().Subject;

        (registro.Operacao, registro.PreenchimentoId).Should().Be((OperacaoDoHistoricoDaResposta.Removido, _enviado.Id));
        (registro.OcorrenciaId, registro.GrupoCodigo, registro.MembroId).Should().Be((pessoa.Id, "COMPOSICAO_FAMILIAR", "membro-1"));
        registro.ValorJson.Should().BeNull();
        registro.ValorCifrado.Should().BeNull();
    }

    [Fact(DisplayName = "Na resposta com vários valores, só a posição que mudou entra")]
    public async Task Registrar_ListaComUmValorAlterado_GravaSoAPosicao()
    {
        LinhasDaInscricao antes = Linhas(NaPosicao(Texto("EDICOES", "2024"), 0), NaPosicao(Texto("EDICOES", "2025"), 1));
        LinhasDaInscricao depois = Linhas(NaPosicao(Texto("EDICOES", "2024"), 0), NaPosicao(Texto("EDICOES", "2027"), 1));

        (await RegistrarAsync(antes, depois)).Should().ContainSingle().Which.Posicao.Should().Be(1);
    }

    [Fact(DisplayName = "O que está em preenchimento em rascunho não entra")]
    public async Task Registrar_PreenchimentoEmRascunho_NaoGrava()
    {
        PreenchimentoDoFormularioRecord rascunho = Preenchimento(SituacaoDoPreenchimento.Rascunho);
        RespostaDaInscricaoRecord resposta = Texto("NOME_MAE", "Maria");
        resposta.PreenchimentoId = rascunho.Id;

        (await RegistrarAsync(Linhas(), new([resposta], [], [], [], [rascunho]))).Should().BeEmpty();
    }

    [Fact(DisplayName = "A cópia do que havia antes não muda quando a gravação altera a linha no lugar")]
    public async Task Copiar_LinhaAlteradaDepois_ConservaOValorAnterior()
    {
        RespostaDaInscricaoRecord linha = Texto("NOME_MAE", "Maria");
        ValoresEnviados antes = ValoresEnviados.Copiar(Linhas(linha), []);
        linha.ValorTexto = "Joana";

        IReadOnlyList<HistoricoDaResposta> registros = await RegistrarAsync(antes, ValoresEnviados.Copiar(Linhas(linha), []));

        registros.Should().ContainSingle().Which.ValorJson.Should().Be("\"Joana\"");
    }

    [Fact(DisplayName = "O aceite que só muda de ordem não é mudança")]
    public async Task Registrar_AceitesEmOutraOrdem_NaoGrava()
    {
        Guid versao = Guid.NewGuid();
        LinhasDaInscricao antes = ComAceites(Aceite("TERMO_A", 0, versao), Aceite("TERMO_B", 1, versao));
        LinhasDaInscricao depois = ComAceites(Aceite("TERMO_B", 0, versao), Aceite("TERMO_A", 1, versao));

        (await RegistrarAsync(antes, depois)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O aceite de outra versão do termo entra com a versão e o código de conferência dela")]
    public async Task Registrar_AceiteDeOutraVersao_GravaAVersaoAceita()
    {
        Guid nova = Guid.NewGuid();

        HistoricoDaResposta registro = (await RegistrarAsync(ComAceites(Aceite("TERMO_A", 0, Guid.NewGuid())), ComAceites(Aceite("TERMO_A", 0, nova))))
            .Should().ContainSingle().Subject;

        registro.Tipo.Should().Be(TipoDoValorDeResposta.Aceite);
        registro.DadoCodigo.Should().Be("TERMO_A");
        registro.ValorJson.Should().Be($$"""{"versaoId":"{{nova}}","hashVersao":"hash-{{nova}}"}""");
    }

    [Fact(DisplayName = "O mesmo termo aceito em dois formulários gera um registro de cada formulário")]
    public async Task Registrar_MesmoTermoEmDoisFormularios_GravaOsDois()
    {
        PreenchimentoDoFormularioRecord outro = Preenchimento(SituacaoDoPreenchimento.Enviado);
        AceiteDaInscricaoRecord doOutro = Aceite("TERMO_A", 0, Guid.NewGuid());
        doOutro.PreenchimentoId = outro.Id;
        LinhasDaInscricao depois = ComAceites(Aceite("TERMO_A", 0, Guid.NewGuid()), doOutro);
        depois.Preenchimentos.Add(outro);

        (await RegistrarAsync(Linhas(), depois)).Select(static r => r.PreenchimentoId).Should().BeEquivalentTo([_enviado.Id, outro.Id]);
    }

    private static Task<IReadOnlyList<HistoricoDaResposta>> RegistrarAsync(LinhasDaInscricao antes, LinhasDaInscricao depois) =>
        RegistrarAsync(ValoresEnviados.Copiar(antes, antes.Ocorrencias), ValoresEnviados.Copiar(depois, depois.Ocorrencias));

    private static async Task<IReadOnlyList<HistoricoDaResposta>> RegistrarAsync(ValoresEnviados antes, ValoresEnviados depois)
    {
        List<HistoricoDaResposta> registros = [];
        IHistoricoDaInscricaoRepository historicos = Substitute.For<IHistoricoDaInscricaoRepository>();
        historicos.Adicionar(Arg.Do<HistoricoDaResposta>(registros.Add));
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(static c => c.ArgAt<byte[]>(1)[1..]);
        await new HistoricoDasRespostasNoEnvio(historicos, new ValorGravadoDaResposta(cifra, new RespostasCifradasLidas()))
            .RegistrarAsync(Autoria, antes, depois, CancellationToken.None);
        return registros;
    }

    private LinhasDaInscricao Linhas(params RespostaDaInscricaoRecord[] respostas) => new([.. respostas], [], [], [], [_enviado]);

    private LinhasDaInscricao ComAceites(params AceiteDaInscricaoRecord[] aceites) => new([], [], [], [.. aceites], [_enviado]);

    private RespostaDaInscricaoRecord Texto(string dado, string valor) => new()
    {
        PreenchimentoId = _enviado.Id,
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = valor,
    };

    // O primeiro byte faz o papel da parte sorteada da cifra: muda sem que o valor mude.
    private RespostaDaInscricaoRecord Cifrada(string dado, byte sorteado, string valor)
    {
        RespostaDaInscricaoRecord linha = Texto(dado, valor);
        linha.ValorTexto = null;
        linha.ValorCifrado = [sorteado, .. Encoding.UTF8.GetBytes($"\"{valor}\"")];
        return linha;
    }

    private static RespostaDaInscricaoRecord NaPosicao(RespostaDaInscricaoRecord linha, int posicao)
    {
        linha.Posicao = posicao;
        return linha;
    }

    private static RespostaDaInscricaoRecord DaPessoa(OcorrenciaDeGrupoDaInscricaoRecord pessoa, RespostaDaInscricaoRecord linha)
    {
        linha.OcorrenciaId = pessoa.Id;
        return linha;
    }

    private static OcorrenciaDeGrupoDaInscricaoRecord Pessoa(string membro) =>
        new() { Id = Guid.NewGuid(), GrupoCodigo = "COMPOSICAO_FAMILIAR", MembroId = membro };

    private AceiteDaInscricaoRecord Aceite(string termo, int ordem, Guid versao) =>
        new() { PreenchimentoId = _enviado.Id, TermoCodigo = termo, Ordem = ordem, VersaoId = versao, HashVersao = $"hash-{versao}" };

    private static PreenchimentoDoFormularioRecord Preenchimento(SituacaoDoPreenchimento situacao) =>
        new() { Id = Guid.NewGuid(), FaseChave = "INSCRICAO", Situacao = situacao };
}
