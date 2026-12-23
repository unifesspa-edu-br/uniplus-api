namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>Os dados calculados no histórico do envio: o que o sistema gravou depois do envio e a idade das pessoas da família.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class HistoricoDosDadosCalculadosNoEnvioTests(InscricaoDbFixture fixture)
{
    private const string FaixaEtaria = "FAIXA_ETARIA";
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private static readonly DateTimeOffset PrimeiroEnvio = new(2027, 1, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "A faixa etária que o sistema gravou depois do envio só volta ao histórico quando a data de nascimento muda")]
    public async Task Reenvio_FaixaEtariaGravadaDepois_RegistraSoQuandoONascimentoMuda()
    {
        CenarioDoHistoricoDoEnvio cenario = new(fixture);
        InscricaoRequest pedido = await cenario.PrepararAsync(nameof(Reenvio_FaixaEtariaGravadaDepois_RegistraSoQuandoONascimentoMuda));
        Inscricao enviada = await cenario.EnviarAsync(pedido);
        await GravarFaixaEtariaAsync(cenario, enviada);

        await cenario.EnviarAsync(pedido);
        (await cenario.HistoricoDoUltimoEnvioAsync()).Should().BeEmpty();
        await cenario.EnviarAsync(CenarioDoHistoricoDoEnvio.Com(pedido, ("DATA_NASCIMENTO", "1990-01-01")));

        List<HistoricoDaResposta> historico = await cenario.HistoricoDoUltimoEnvioAsync();
        historico.Select(static h => h.DadoCodigo).Should().BeEquivalentTo("DATA_NASCIMENTO", "IDADE_NA_DATA_DO_ENVIO", FaixaEtaria);
        historico.Single(static h => h.DadoCodigo == FaixaEtaria).Should().BeEquivalentTo(
            new { Origem = OrigemDaResposta.Calculada, Autoria = AutoriaDoHistorico.PessoaCandidata, Operacao = OperacaoDoHistoricoDaResposta.Gravado, ValorJson = "36" });
    }

    private async Task GravarFaixaEtariaAsync(CenarioDoHistoricoDoEnvio cenario, Inscricao enviada)
    {
        await using UniPlusDbContext db = cenario.Cenario.CriarDbContext();
        GravacaoDosDadosCalculados gravacao = new(db, cenario.Cenario.NovoRepositorioDeInscricao(db),
            new HistoricoDaInscricaoRepository(db), RepositoriosDaInscricaoDeTeste.Valores(fixture));
        IReadOnlyDictionary<Guid, int> lidas = await gravacao.PrepararAsync(
            [new(enviada.Id, enviada.Revisao, FaixaEtaria, JsonSerializer.SerializeToElement(26), new DateOnly(2026, 12, 1))], cenario.UltimoEnvio.AddSeconds(1));
        await db.SaveChangesAsync();
        (await gravacao.TentarAvancarRevisoesAsync(lidas)).Should().BeTrue();
    }

    [Fact(DisplayName = "Mudar o nascimento de uma pessoa da família registra a idade recalculada, e o comprovante anterior não guarda idade, documento nem dado de cifra individual dela")]
    public async Task Reenvio_NascimentoDaPessoaAlterado_RegistraAIdadeRecalculada()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await EnviarAsync(cenario, inscricao.Id, Pessoa("rg-1", "PESSOA_CIS", "2009-01-29"), PrimeiroEnvio);
        (await HistoricoAsync(inscricao.Id, PrimeiroEnvio)).Should().Contain(static h => h.DadoCodigo == IdadeDoMembro.Idade && h.ValorJson == "18");

        await EnviarAsync(cenario, inscricao.Id, Pessoa("rg-1", "PESSOA_CIS", "2009-01-29"), PrimeiroEnvio.AddMinutes(1));
        (await HistoricoAsync(inscricao.Id, PrimeiroEnvio.AddMinutes(1))).Should().BeEmpty("nada mudou, nem o que o sistema calcula");
        await EnviarAsync(cenario, inscricao.Id, Pessoa("rg-2", "PREFIRO_NAO_INFORMAR", "2010-01-29"), PrimeiroEnvio.AddMinutes(2));

        ConferirRecalculo(await HistoricoAsync(inscricao.Id, PrimeiroEnvio.AddMinutes(2)));
        ConferirComprovanteAnterior((await cenario.ComprovantesGravadosAsync(inscricao.Id)).MinBy(static c => c.Instante)!);
    }

    private async Task<List<HistoricoDaResposta>> HistoricoAsync(Guid inscricaoId, DateTimeOffset envio) =>
        [.. (await new CenarioDoHistoricoDoEnvio(fixture).HistoricoAsync(inscricaoId)).Where(h => h.RegistradoEm == envio)];

    private static void ConferirRecalculo(List<HistoricoDaResposta> historico)
    {
        historico.Should().AllSatisfy(static h => (h.GrupoCodigo, h.MembroId, h.Operacao).Should().Be((Familia, "pessoa-1", OperacaoDoHistoricoDaResposta.Gravado)));
        historico.Where(static h => h.ValorCifrado is not null).Select(static h => h.DadoCodigo).Should().BeEquivalentTo("RG_NUMERO", "IDENTIDADE_GENERO");
        historico.Where(static h => h.ValorCifrado is null).Select(static h => (h.DadoCodigo, h.Origem, h.ValorJson)).Should().BeEquivalentTo(
        [
            (IdadeDoMembro.Nascimento, OrigemDaResposta.Informada, "\"2010-01-29\""),
            (IdadeDoMembro.Idade, OrigemDaResposta.Calculada, "17"),
            (IdadeDoMembro.Maioridade, OrigemDaResposta.Calculada, "false"),
        ]);
    }

    private static void ConferirComprovanteAnterior(ComprovanteInscricao anterior)
    {
        OcorrenciaDeGrupoInscricao pessoa = anterior.Grupos[Familia].Single();
        pessoa.Respostas.Keys.Should().Equal(IdadeDoMembro.Nascimento);
        pessoa.Respostas[IdadeDoMembro.Nascimento].GetString().Should().Be("2009-01-29");
        pessoa.Calculadas.Should().BeEmpty();
        anterior.Respostas.Keys.Concat(anterior.RespostasSensiveis.Keys).Should().NotContain(["CPF", "CIN_NUMERO"]);
    }

    private static async Task EnviarAsync(CenarioDaInscricaoGravada cenario, Guid id, OcorrenciaDeGrupoInscricao pessoa, DateTimeOffset instante)
    {
        await using UniPlusDbContext db = cenario.CriarDbContext();
        InscricaoRepository repositorio = cenario.Repositorio(db);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(id))!;
        int revisao = inscricao.Revisao;
        ComprovanteInscricao comprovante = Submeter(inscricao, pessoa, instante);
        await repositorio.AtualizarAsync(inscricao, [FormulariosDoProcessoDeTeste.Inscricao], instante, revisao);
        await cenario.Comprovantes(db).AdicionarComprovanteAsync(comprovante);
        await db.SaveChangesAsync();
    }

    private static OcorrenciaDeGrupoInscricao Pessoa(string rg, string genero, string nascimento) =>
        new("pessoa-1", Respostas(("RG_NUMERO", rg), ("IDENTIDADE_GENERO", genero), (IdadeDoMembro.Nascimento, nascimento)));

    private static ComprovanteInscricao Submeter(Inscricao inscricao, OcorrenciaDeGrupoInscricao pessoa, DateTimeOffset instante)
    {
        string cpf = PersonasDeTeste.FernandaDrumond.Valor;
        Dictionary<string, JsonElement> respostas = Respostas(("CPF", cpf), ("CIN_NUMERO", cpf));
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal) { [Familia] = [pessoa] };
        ResultadoDaAvaliacaoDaInscricao avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with { Formulario = Avaliar(respostas, grupos) };
        return inscricao.Submeter("000407", PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null), respostas, grupos, []),
            ComPessoaCompleta(), new ApuracaoDoEnvio(avaliacao, Respostas(), DerivadosDoSistemaInscricao.DefinicoesDasRespostas, []), PrecondicaoDe(inscricao), instante).Value!;
    }

    private static RespostasAdmitidas ComPessoaCompleta() => new(
        new Dictionary<string, DefinicaoDaResposta>(DefinicoesDasRespostas, StringComparer.Ordinal)
        {
            ["CIN_NUMERO"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
            [IdadeDoMembro.Nascimento] = new(TipoDoValorDeResposta.Data, Multivalorado: false, Identificador: false),
        },
        new HashSet<string>(["CPF", "CIN_NUMERO"], StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [Familia] = new HashSet<string>(["RG_NUMERO", "IDENTIDADE_GENERO", IdadeDoMembro.Nascimento], StringComparer.Ordinal),
        },
        new HashSet<Guid> { OfertaDoProcesso }, new Dictionary<TermoNoFormulario, TermoAdmitido>(),
        FormulariosDoProcessoDeTeste.Produtores(["CPF", "CIN_NUMERO"], [Familia]));

    private static AvaliacaoFormulario Avaliar(Dictionary<string, JsonElement> respostas, Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos)
    {
        DefinicaoGrupo familia = new(Familia, null, Obrigatoriedade.Sempre, 1, null, [new DefinicaoItem(IdadeDoMembro.Nascimento, null, Obrigatoriedade.Sempre, [])], false);
        return AvaliadorFormulario.Avaliar(new DefinicaoFormulario([new DefinicaoPagina("FAMILIA", null, [], [familia])], [], []),
            EntradaAvaliacaoFormulario.SoComRespostas(respostas) with
            {
                RespostasDosGrupos = InscricaoRequestMapper.ParaAvaliacao(grupos),
                Referencias = new Dictionary<string, DateOnly> { [IdadeDoMembro.Idade] = new(2027, 1, 29), [IdadeDoMembro.Maioridade] = new(2027, 1, 29) },
            });
    }
}
