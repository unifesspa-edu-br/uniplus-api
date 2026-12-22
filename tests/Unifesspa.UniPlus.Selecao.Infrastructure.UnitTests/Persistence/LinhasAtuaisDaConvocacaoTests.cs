namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LinhasAtuaisDaConvocacaoTests
{
    private const string Habilitacao = "HABILITACAO";
    private const string OutroFormulario = "PRE_HABILITACAO";
    private const string Familia = "FAMILIA";

    private readonly PreenchimentoDoFormularioRecord _proprio = Preenchimento(Habilitacao, SituacaoDoPreenchimento.Rascunho);
    private readonly PreenchimentoDoFormularioRecord _deOutraConvocacao = Preenchimento(Habilitacao, SituacaoDoPreenchimento.Rascunho);
    private readonly PreenchimentoDoFormularioRecord _deOutroFormulario = Preenchimento(OutroFormulario, SituacaoDoPreenchimento.Enviado);

    [Fact(DisplayName = "Só se alteram as respostas que o formulário pergunta na versão da chamada, de qualquer convocação dele")]
    public void Selecionar_PerguntaRetiradaOuDeOutroFormulario_FicaIntacta()
    {
        LinhasDaInscricao guardadas = Guardadas(
            Resposta(_deOutraConvocacao, "RENDA", "1"), Resposta(_deOutraConvocacao, "PERGUNTA_RETIRADA", "2"), Resposta(_deOutroFormulario, "DADO_ANTERIOR", "3"));

        Atuais(guardadas, Desejadas()).Selecionar().Respostas.Select(static r => r.DadoCodigo).Should().Equal("RENDA");
    }

    [Fact(DisplayName = "A resposta que outro formulário guardou com a mesma chave é atualizada, porque a chave é única na inscrição")]
    public void Selecionar_MesmaChaveEmOutroFormulario_Entra()
    {
        LinhasDaInscricao guardadas = Guardadas(Resposta(_deOutroFormulario, "RENDA", "1"));

        Atuais(guardadas, Desejadas(Resposta(_proprio, "RENDA", "2"))).Selecionar().Respostas.Should().ContainSingle();
        Atuais(guardadas, Desejadas()).Selecionar().Respostas.Should().BeEmpty("nada substitui a resposta, e ela não é deste formulário");
    }

    [Fact(DisplayName = "Da pessoa do grupo, a resposta que a versão não pergunta não se apaga")]
    public void Selecionar_PessoaComPerguntaRetirada_SoAPerguntadaEntra()
    {
        OcorrenciaDeGrupoDaInscricaoRecord mae = Pessoa(_deOutraConvocacao, "mae");
        LinhasDaInscricao guardadas = Guardadas(
            Resposta(_deOutraConvocacao, "RENDA", "1", mae), Resposta(_deOutraConvocacao, "PERGUNTA_RETIRADA", "2", mae));
        guardadas.Ocorrencias.Add(mae);

        LinhasDaInscricao atuais = Atuais(guardadas, Desejadas()).Selecionar();

        atuais.Ocorrencias.Should().Equal(mae);
        atuais.Respostas.Select(static r => r.DadoCodigo).Should().Equal("RENDA");
    }

    [Fact(DisplayName = "O aceite dado em outra convocação não se altera")]
    public void Selecionar_AceiteDeOutraConvocacao_FicaIntacto()
    {
        LinhasDaInscricao guardadas = Guardadas();
        AceiteDaInscricaoRecord proprio = new() { PreenchimentoId = _proprio.Id, TermoCodigo = "TERMO" };
        guardadas.Aceites.AddRange([proprio, new() { PreenchimentoId = _deOutraConvocacao.Id, TermoCodigo = "TERMO" }]);

        Atuais(guardadas, Desejadas()).Selecionar().Aceites.Should().Equal(proprio);
    }

    private static LinhasAtuaisDaConvocacao Atuais(LinhasDaInscricao guardadas, LinhasDaInscricao desejadas) =>
        new(guardadas, desejadas, DaConvocacao());

    private LinhasDaInscricao Guardadas(params RespostaDaInscricaoRecord[] respostas) =>
        new([.. respostas], [], [], [], [_proprio, _deOutraConvocacao, _deOutroFormulario]);

    private LinhasDaInscricao Desejadas(params RespostaDaInscricaoRecord[] respostas) => new([.. respostas], [], [], [], [_proprio]);

    private static PreenchimentoDaConvocacao DaConvocacao()
    {
        Inscricao inscricao = Inscricao.Iniciar(Guid.CreateVersion7(), PersonasDeTeste.KevinCarvalho, "conta-ficticia", "emissor-ficticio",
            Guid.CreateVersion7(), RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        PreenchimentoDoCandidato vazio = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);
        return PreenchimentoDaConvocacao.Abrir(inscricao,
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "fase_habilitacao", new("LB_EP", "Baixa renda e escola pública")),
            Habilitacao, vazio, [], Admitidas());
    }

    private static RespostasAdmitidas Admitidas() => new(
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal) { ["RENDA"] = new(TipoDoValorDeResposta.Texto, false, false) },
        new HashSet<string>(StringComparer.Ordinal) { "RENDA" },
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal) { [Familia] = new HashSet<string>(StringComparer.Ordinal) { "RENDA" } },
        new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(),
        new FormulariosDasRespostas(
            new Dictionary<string, string> { ["RENDA"] = Habilitacao },
            new Dictionary<string, string> { [Familia] = Habilitacao },
            new Dictionary<string, string> { [Habilitacao] = "fase_habilitacao" }));

    private static PreenchimentoDoFormularioRecord Preenchimento(string formulario, SituacaoDoPreenchimento situacao) =>
        new() { Id = Guid.CreateVersion7(), FormularioCodigo = formulario, Situacao = situacao };

    private static OcorrenciaDeGrupoDaInscricaoRecord Pessoa(PreenchimentoDoFormularioRecord preenchimento, string membro) =>
        new() { Id = Guid.CreateVersion7(), PreenchimentoId = preenchimento.Id, GrupoCodigo = Familia, MembroId = membro };

    private static RespostaDaInscricaoRecord Resposta(
        PreenchimentoDoFormularioRecord preenchimento, string dado, string valor, OcorrenciaDeGrupoDaInscricaoRecord? pessoa = null) => new()
        {
            Id = Guid.CreateVersion7(),
            PreenchimentoId = preenchimento.Id,
            OcorrenciaId = pessoa?.Id,
            DadoCodigo = dado,
            Tipo = TipoDoValorDeResposta.Texto,
            ValorTexto = valor,
        };
}
