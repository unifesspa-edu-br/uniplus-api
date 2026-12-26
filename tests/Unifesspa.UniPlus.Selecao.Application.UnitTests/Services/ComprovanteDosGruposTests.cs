namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ComprovanteDeTeste;

/// <summary>Os números de documento informados nos grupos, como o comprovante os mostra ao dono e à unidade.</summary>
public sealed class ComprovanteDosGruposTests
{
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private const string Dependentes = "DEPENDENTES";
    private const string Parentesco = "PARENTESCO_MEMBRO_FAMILIA";
    private const string DadoCpf = "CPF_DO_MEMBRO";
    private const string CpfSemClassificacao = "CPF_DO_RESPONSAVEL";
    private const string Rg = "RG_DO_MEMBRO";

    private static readonly Cpf DaCandidata = PersonasDeTeste.FernandaDrumond;
    private static readonly Cpf DaMae = PersonasDeTeste.KevinCarvalho;
    private static readonly Cpf DoIrmao = PersonasDeTeste.ErickIsaacRamos;
    private static readonly Cpf DoResponsavel = Cpf.Criar(PersonasDeTeste.Candidatas[2].Cpf).Value!;

    [Fact(DisplayName = "O dono vê o CPF de cada familiar completo, na ocorrência certa, e os demais números dele")]
    public void Montar_Titular_VeCadaNumeroNaSuaOcorrencia()
    {
        ComprovanteDaInscricaoDto dto = Montar(VisaoDoComprovante.Titular, Familiares());

        ValoresPorOcorrencia(dto, Familia, "CPF").Should().Equal(("a", DaMae.Formatado), ("A", DoIrmao.Formatado), ("eu", null));
        ValoresPorOcorrencia(dto, Familia, "RG").Should().Equal(("a", "RG da mãe"), ("A", null), ("eu", "RG próprio"));
    }

    [Fact(DisplayName = "O CPF de campo sem a classificação de número de documento sai completo para o dono")]
    public void Montar_Titular_CpfSemClassificacao_SaiCompleto()
    {
        ComprovanteDaInscricaoDto dto = Montar(VisaoDoComprovante.Titular, Familiares());

        ValoresPorOcorrencia(dto, Dependentes, "CPF do responsável").Should().Equal(("a", DoResponsavel.Formatado));
    }

    [Fact(DisplayName = "A unidade não recebe número de documento de familiar")]
    public void Montar_Unidade_NaoVeNumeroDeFamiliar()
    {
        ComprovanteDaInscricaoDto dto = Montar(VisaoDoComprovante.Unidade, Familiares());

        string json = JsonSerializer.Serialize(dto);
        json.Should().NotContainAny(DaMae.Valor, DaMae.Formatado, DoIrmao.Valor, DoIrmao.Formatado, DaCandidata.Valor, DaCandidata.Formatado,
            DoResponsavel.Valor, DoResponsavel.Formatado, DaMae.Mascarado, "RG da m", "RG pr");
        dto.Formulario.Secoes.SelectMany(static s => s.Grupos).SelectMany(static g => g.Ocorrencias).SelectMany(static o => o.Itens)
            .Select(static i => i.Rotulo).Distinct().Should().Equal("Parentesco");
    }

    [Theory(DisplayName = "No comprovante já emitido o CPF gravado em claro na ocorrência segue mascarado, para o dono e para a unidade")]
    [InlineData(true)]
    [InlineData(false)]
    public void Montar_ComprovanteJaEmitido_MantemOCpfMascarado(bool doDono)
    {
        Inscricao inscricao = UmaInscricao(DaCandidata);
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas(), grupos: Grupos(
            (Dependentes, [new("a", Respostas((CpfSemClassificacao, DaMae.Valor)))])));

        ComprovanteDaInscricaoDto dto = ComprovanteDeTeste.Montar(
            inscricao, comprovante, VersaoComGrupos(), visao: doDono ? VisaoDoComprovante.Titular : VisaoDoComprovante.Unidade);

        ValoresPorOcorrencia(dto, Dependentes, "CPF do responsável").Should().Equal(("a", DaMae.Mascarado));
    }

    private static ComprovanteDaInscricaoDto Montar(
        VisaoDoComprovante visao, Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> informados)
    {
        Inscricao inscricao = UmaInscricao(DaCandidata);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(), informados, []),
            Respostas(), Definicoes(), FormulariosDasRespostas.Vazio);
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(inscricao.Id, "00000001", Instante,
            formulario.PreenchimentoParaOComprovante(), Respostas(), [], ModalidadesDoEnvio.DoComprovante(null, null));

        return ComprovanteDeTeste.Montar(inscricao, comprovante, VersaoComGrupos(), visao: visao);
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Familiares() => Grupos(
        (Familia,
        [
            new("a", Respostas((Parentesco, "PAI_OU_MAE"), (DadoCpf, DaMae.Valor), (Rg, "RG da mãe"))),
            new("A", Respostas((Parentesco, "IRMAO"), (DadoCpf, DoIrmao.Valor))),
            new("eu", Respostas((Parentesco, CandidatoComoMembro.ProprioCandidato), (DadoCpf, DaCandidata.Valor), (Rg, "RG próprio"))),
        ]),
        (Dependentes, [new("a", Respostas((CpfSemClassificacao, DoResponsavel.Valor)))]));

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos(
        params (string Grupo, OcorrenciaDeGrupoInscricao[] Ocorrencias)[] grupos) =>
        grupos.ToDictionary(static g => g.Grupo, static g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)g.Ocorrencias, StringComparer.Ordinal);

    private static Dictionary<string, DefinicaoDaResposta> Definicoes() => new(StringComparer.Ordinal)
    {
        [Parentesco] = DefinicaoDaResposta.De(TipoDeCampo.Texto, "PESSOAL"),
        [DadoCpf] = DefinicaoDaResposta.De(TipoDeCampo.Texto, "IDENTIFICADOR", "CPF"),
        [CpfSemClassificacao] = DefinicaoDaResposta.De(TipoDeCampo.Texto, "PESSOAL", "CPF"),
        [Rg] = DefinicaoDaResposta.De(TipoDeCampo.Texto, "IDENTIFICADOR"),
    };

    private static EnvelopeReidratado VersaoComGrupos() => Envelope(grupos:
    [
        GrupoColetadoDeTeste.Agrupando(Familia, 1).ComOcorrencias(1, null).IncluindoOCandidato().ComCampos(
            DadoColetadoDeTeste.Coletando(Parentesco, 0).ComRotulo("Parentesco").DeTexto("LIVRE").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir(),
            DadoColetadoDeTeste.Coletando(DadoCpf, 1).ComRotulo("CPF").DeTexto("CPF").ComClassificacao("IDENTIFICADOR").Construir(),
            Texto(Rg, "RG", 2, "IDENTIFICADOR")).Construir(),
        GrupoColetadoDeTeste.Agrupando(Dependentes, 2).ComOcorrencias(0, null).ComCampos(
            DadoColetadoDeTeste.Coletando(CpfSemClassificacao, 0).ComRotulo("CPF do responsável").DeTexto("CPF").Construir()).Construir(),
    ]);

    private static IEnumerable<(string, string?)> ValoresPorOcorrencia(ComprovanteDaInscricaoDto dto, string grupo, string rotulo) =>
        dto.Formulario.Secoes.SelectMany(static s => s.Grupos).Single(g => g.Codigo == grupo).Ocorrencias
            .Select(o => (o.Id, o.Itens.SingleOrDefault(i => i.Rotulo == rotulo)?.Valor?.GetString()));
}
