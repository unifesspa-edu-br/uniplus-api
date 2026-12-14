namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal static class PreenchimentosDaInscricao
{
    public static IQueryable<PreenchimentoDoFormularioRecord> ParaGravar(
        IQueryable<PreenchimentoDoFormularioRecord> preenchimentos, Guid inscricaoId, string[] formularios, string[] retirados) =>
        preenchimentos.Where(p => p.InscricaoId == inscricaoId && p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId == null)
            .Where(p => formularios.Contains(p.FormularioCodigo!) || (p.Situacao == SituacaoDoPreenchimento.Rascunho && retirados.Contains(p.FormularioCodigo!)));

    public static void RemoverSemVinculos(
        UniPlusDbContext contexto, PreenchimentoDoFormularioRecord preenchimento, bool temDocumento, bool temAlteracao)
    {
        if (!temDocumento && !temAlteracao)
        {
            contexto.PreenchimentosDoFormulario.Remove(preenchimento);
        }
    }

    public static List<PreenchimentoDoFormularioRecord> Preparar(
        Inscricao inscricao, IEnumerable<PreenchimentoDoFormularioRecord> existentes, DateTimeOffset agora)
    {
        List<PreenchimentoDoFormularioRecord> formularios = [.. existentes.Where(static p => p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId is null)];
        foreach ((string codigo, string fase) in inscricao.Formulario.FormulariosDasRespostas.FasesDosFormularios)
        {
            PreenchimentoDoFormularioRecord? preenchimento = formularios.Find(p => p.FormularioCodigo == codigo);
            if (preenchimento is null)
            {
                preenchimento = Criar(inscricao, codigo, fase, agora);
                formularios.Add(preenchimento);
            }
        }

        return formularios;
    }

    private static PreenchimentoDoFormularioRecord Criar(Inscricao inscricao, string codigo, string fase, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao.Id,
        FormularioCodigo = codigo,
        FaseChave = fase,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = agora,
        UpdatedAt = agora,
    };

    public static void Atualizar(Inscricao inscricao, IEnumerable<PreenchimentoDoFormularioRecord> preenchimentos, DateTimeOffset agora, DateTimeOffset instante, IReadOnlyCollection<string> formulariosDaInscricao)
    {
        foreach (PreenchimentoDoFormularioRecord preenchimento in preenchimentos)
        {
            string? fase = inscricao.Formulario.FormulariosDasRespostas.FaseDoFormulario(preenchimento.FormularioCodigo!);
            bool enviar = inscricao.Estado.Situacao == SituacaoInscricao.Enviada && formulariosDaInscricao.Contains(preenchimento.FormularioCodigo!);
            if (fase is not null || enviar)
            {
                Atualizar(preenchimento, inscricao, fase ?? preenchimento.FaseChave, agora, instante, enviar);
            }
        }
    }

    private static void Atualizar(PreenchimentoDoFormularioRecord preenchimento, Inscricao inscricao, string fase, DateTimeOffset agora, DateTimeOffset instante, bool enviar)
    {
        if (preenchimento.Situacao != SituacaoDoPreenchimento.Rascunho)
        {
            return;
        }

        preenchimento.FaseChave = fase;
        preenchimento.VersaoConfiguracaoId = inscricao.Formulario.VersaoFormularioId;
        preenchimento.UpdatedAt = agora;
        if (enviar)
        {
            preenchimento.Situacao = SituacaoDoPreenchimento.Enviado;
            preenchimento.EnviadoEm = instante;
            preenchimento.EnviadoPor = inscricao.Titular.ContaId;
        }
    }

    public static void Atribuir(Inscricao inscricao, LinhasDaInscricao linhas)
    {
        Dictionary<string, Guid> ids = linhas.Preenchimentos.ToDictionary(p => p.FormularioCodigo!, p => p.Id, StringComparer.Ordinal);
        Dictionary<Guid, Guid> grupos = [];
        foreach (OcorrenciaDeGrupoDaInscricaoRecord pessoa in linhas.Ocorrencias)
        {
            pessoa.PreenchimentoId = Id(inscricao, ids, pessoa.GrupoCodigo, inscricao.Formulario.FormulariosDasRespostas.FormularioDoGrupo(pessoa.GrupoCodigo));
            grupos.Add(pessoa.Id, pessoa.PreenchimentoId);
        }

        AtribuirRespostas(inscricao, linhas, ids, grupos);
    }

    private static void AtribuirRespostas(Inscricao inscricao, LinhasDaInscricao linhas, Dictionary<string, Guid> ids, Dictionary<Guid, Guid> grupos)
    {
        foreach (RespostaDaInscricaoRecord resposta in linhas.Respostas)
        {
            resposta.PreenchimentoId = resposta.OcorrenciaId is { } pessoa ? grupos[pessoa] : IdDoDado(inscricao, ids, resposta.DadoCodigo);
        }

        foreach (EnderecoDaInscricaoRecord endereco in linhas.Enderecos)
        {
            endereco.PreenchimentoId = endereco.OcorrenciaId is { } pessoa ? grupos[pessoa] : IdDoDado(inscricao, ids, endereco.DadoCodigo);
        }
    }

    private static Guid IdDoDado(Inscricao inscricao, Dictionary<string, Guid> ids, string codigo) =>
        Id(inscricao, ids, codigo, inscricao.Formulario.FormulariosDasRespostas.FormularioDoDado(codigo));

    private static Guid Id(Inscricao inscricao, Dictionary<string, Guid> ids, string codigo, string? formulario) =>
        formulario is not null && ids.TryGetValue(formulario, out Guid id)
            ? id : throw new InvalidOperationException($"O dado '{codigo}' da inscrição {inscricao.Id} não tem formulário produtor.");

    public static FormulariosDasRespostas Ler(LinhasDaInscricao linhas)
    {
        Dictionary<Guid, string> formularios = linhas.Preenchimentos
            .Where(static p => p.Motivo == MotivoDoPreenchimento.Formulario && p.RecursoId is null)
            .ToDictionary(static p => p.Id, static p => p.FormularioCodigo!);
        return new FormulariosDasRespostas(DadosLidos(linhas, formularios), GruposLidos(linhas, formularios), linhas.Preenchimentos
            .Where(p => formularios.ContainsKey(p.Id)).Select(p => KeyValuePair.Create(p.FormularioCodigo!, p.FaseChave)));
    }

    private static Dictionary<string, string> DadosLidos(LinhasDaInscricao linhas, Dictionary<Guid, string> formularios)
    {
        Dictionary<string, string> dados = new(StringComparer.Ordinal);
        foreach (RespostaDaInscricaoRecord resposta in linhas.Respostas)
        {
            dados[resposta.DadoCodigo] = formularios[resposta.PreenchimentoId];
        }

        foreach (EnderecoDaInscricaoRecord endereco in linhas.Enderecos)
        {
            dados[endereco.DadoCodigo] = formularios[endereco.PreenchimentoId];
        }

        return dados;
    }

    private static Dictionary<string, string> GruposLidos(LinhasDaInscricao linhas, Dictionary<Guid, string> formularios) =>
        linhas.Ocorrencias.GroupBy(static p => p.GrupoCodigo, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, g => formularios[g.First().PreenchimentoId], StringComparer.Ordinal);
}
